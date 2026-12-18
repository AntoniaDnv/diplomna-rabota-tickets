using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;

namespace QueuEase.Services.Implementations;

public class TicketService : ITicketService
{
    public const int MaxIssueAttempts = 5;

    private readonly QueuEaseDbContext db;
    private readonly TimeProvider time;
    private readonly ITicketExpiryService expiry;
    private readonly IQueueNotifier notifier;

    public TicketService(QueuEaseDbContext db, TimeProvider time, ITicketExpiryService expiry, IQueueNotifier notifier)
    {
        this.db = db;
        this.time = time;
        this.expiry = expiry;
        this.notifier = notifier;
    }

    // "A" + 7 → "A007". Numbers above 999 simply get a fourth digit ("A1000").
    public static string FormatDisplayNumber(string prefix, int number)
    {
        return $"{prefix}{number:D3}";
    }

    public async Task<KioskDto?> GetKioskAsync(string kioskToken)
    {
        return await db.Locations
            .Where(l => l.KioskToken == kioskToken
                && l.IsActive
                && l.Organization.Status == OrganizationStatus.Active)
            .Select(l => new KioskDto(
                l.Name,
                l.Services
                    .Where(s => s.IsActive)
                    .OrderBy(s => s.Id)
                    .Select(s => new KioskServiceDto(
                        s.Id,
                        s.Name,
                        s.Prefix,
                        s.Tickets.Count(t => t.Status == TicketStatus.Waiting)))
                    .ToList()))
            .FirstOrDefaultAsync();
    }

    public Task<OperationResult<IssuedTicketDto>> IssueAsync(string kioskToken, int serviceId)
    {
        var services = db.Services.Where(s => s.Location.KioskToken == kioskToken);
        return IssueAsync(services, serviceId, TicketSource.Kiosk, employeeId: null);
    }

    public async Task<OperationResult<IssuedTicketDto>> IssueByStaffAsync(string employeeId, int serviceId)
    {
        var locationId = await db.LocationIdOfAsync(employeeId);
        var services = db.Services.Where(s => s.LocationId == locationId);
        return await IssueAsync(services, serviceId, TicketSource.Staff, employeeId);
    }

    // allowedServices: the services of the kiosk's or the employee's own location.
    private async Task<OperationResult<IssuedTicketDto>> IssueAsync(
        IQueryable<Service> allowedServices, int serviceId, TicketSource source, string? employeeId)
    {
        // Two kiosks can press at the same moment. The database notices it (RowVersion on DailyCounter,
        // unique index on the ticket number) and we simply try again with fresh data (spec 9.1).
        for (var attempt = 1; attempt <= MaxIssueAttempts; attempt++)
        {
            var now = time.GetUtcNow().UtcDateTime;
            var today = SofiaTime.DateOf(now);

            var service = await allowedServices
                .Where(s => s.Id == serviceId
                    && s.IsActive
                    && s.Location.IsActive
                    && s.Location.Organization.Status == OrganizationStatus.Active)
                .Select(s => new { s.Id, s.LocationId, s.Name, s.Prefix, s.Location.AutoPrint })
                .FirstOrDefaultAsync();

            if (service == null)
            {
                return OperationResult<IssuedTicketDto>.Failure("Услугата не е намерена.");
            }

            if (attempt == 1)
            {
                await expiry.ExpireOldTicketsAsync(service.LocationId);
            }

            // One row per location + service + day keeps the last number. The first ticket of the day creates it.
            var dailyCounter = await db.DailyCounters.FirstOrDefaultAsync(c =>
                c.LocationId == service.LocationId && c.ServiceId == service.Id && c.Date == today);

            if (dailyCounter == null)
            {
                dailyCounter = new DailyCounter { LocationId = service.LocationId, ServiceId = service.Id, Date = today };
                db.DailyCounters.Add(dailyCounter);
            }

            dailyCounter.LastNumber++;

            var ticket = new Ticket
            {
                LocationId = service.LocationId,
                ServiceId = service.Id,
                IssuedServiceId = service.Id,
                IssueDate = today,
                SequenceNumber = dailyCounter.LastNumber,
                DisplayNumber = FormatDisplayNumber(service.Prefix, dailyCounter.LastNumber),
                Status = TicketStatus.Waiting,
                Source = source,
                IssuedAt = now,
                QueuedAt = now,
            };
            ticket.Events.Add(new TicketEvent
            {
                Type = TicketEventType.Issued,
                ToServiceId = service.Id,
                EmployeeId = employeeId,
                OccurredAt = now,
            });
            db.Tickets.Add(ticket);

            try
            {
                // One SaveChanges = one transaction: the new number and the ticket are saved together or not at all.
                await db.SaveChangesAsync();
                await notifier.QueueChangedAsync(service.LocationId);

                return OperationResult<IssuedTicketDto>.Success(
                    new IssuedTicketDto(ticket.Id, ticket.DisplayNumber, service.Name, SofiaTime.ToLocal(now), service.AutoPrint));
            }
            catch (DbUpdateConcurrencyException)
            {
                // Someone changed the daily counter after we read it.
            }
            catch (DbUpdateException exception) when (SqlErrors.IsUniqueViolation(exception))
            {
                // Someone created the same daily counter or the same number first.
            }

            // Forget the failed entities, so the next attempt reads fresh rows from the database.
            db.ChangeTracker.Clear();
        }

        return OperationResult<IssuedTicketDto>.Failure("Моля, опитайте отново.");
    }

    public Task<IssuedTicketDto?> GetIssuedTicketAsync(string kioskToken, int ticketId)
    {
        return FindIssuedTodayAsync(db.Tickets.Where(t => t.Location.KioskToken == kioskToken), ticketId);
    }

    public async Task<IssuedTicketDto?> GetIssuedTicketForStaffAsync(string employeeId, int ticketId)
    {
        var locationId = await db.LocationIdOfAsync(employeeId);
        return await FindIssuedTodayAsync(db.Tickets.Where(t => t.LocationId == locationId), ticketId);
    }

    private async Task<IssuedTicketDto?> FindIssuedTodayAsync(IQueryable<Ticket> tickets, int ticketId)
    {
        var today = SofiaTime.DateOf(time.GetUtcNow().UtcDateTime);

        // Only today's tickets: ticket ids are sequential, so without this check
        // anyone with the kiosk link could browse the whole history by changing the id.
        return await tickets
            .Where(t => t.Id == ticketId && t.IssueDate == today)
            .Select(t => new IssuedTicketDto(
                t.Id, t.DisplayNumber, t.IssuedService.Name, SofiaTime.ToLocal(t.IssuedAt), t.Location.AutoPrint))
            .FirstOrDefaultAsync();
    }
}
