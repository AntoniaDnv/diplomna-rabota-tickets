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

    public TicketService(QueuEaseDbContext db, TimeProvider time)
    {
        this.db = db;
        this.time = time;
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

    public async Task<OperationResult<IssuedTicketDto>> IssueAsync(string kioskToken, int serviceId)
    {
        // Two kiosks can press at the same moment. The database notices it (RowVersion on DailyCounter,
        // unique index on the ticket number) and we simply try again with fresh data (spec 9.1).
        for (var attempt = 1; attempt <= MaxIssueAttempts; attempt++)
        {
            var now = time.GetUtcNow().UtcDateTime;
            var today = SofiaTime.DateOf(now);

            var service = await db.Services
                .Where(s => s.Id == serviceId
                    && s.IsActive
                    && s.Location.KioskToken == kioskToken
                    && s.Location.IsActive
                    && s.Location.Organization.Status == OrganizationStatus.Active)
                .Select(s => new { s.Id, s.LocationId, s.Name, s.Prefix })
                .FirstOrDefaultAsync();

            if (service == null)
            {
                return OperationResult<IssuedTicketDto>.Failure("Услугата не е намерена.");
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
                Source = TicketSource.Kiosk,
                IssuedAt = now,
                QueuedAt = now,
            };
            ticket.Events.Add(new TicketEvent { Type = TicketEventType.Issued, ToServiceId = service.Id, OccurredAt = now });
            db.Tickets.Add(ticket);

            try
            {
                // One SaveChanges = one transaction: the new number and the ticket are saved together or not at all.
                await db.SaveChangesAsync();

                return OperationResult<IssuedTicketDto>.Success(
                    new IssuedTicketDto(ticket.Id, ticket.DisplayNumber, service.Name, SofiaTime.ToLocal(now)));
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

    public async Task<IssuedTicketDto?> GetIssuedTicketAsync(string kioskToken, int ticketId)
    {
        var today = SofiaTime.DateOf(time.GetUtcNow().UtcDateTime);

        // Only today's tickets: ticket ids are sequential, so without this check
        // anyone with the kiosk link could browse the whole history by changing the id.
        return await db.Tickets
            .Where(t => t.Id == ticketId && t.Location.KioskToken == kioskToken && t.IssueDate == today)
            .Select(t => new IssuedTicketDto(t.Id, t.DisplayNumber, t.IssuedService.Name, SofiaTime.ToLocal(t.IssuedAt)))
            .FirstOrDefaultAsync();
    }
}
