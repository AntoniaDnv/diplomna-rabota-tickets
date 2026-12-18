using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Data.Seeding;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;

namespace QueuEase.Services.Implementations;

public class ReportService : IReportService
{
    public const int MaxDays = 366;
    public const int LatestTicketsShown = 100;

    private readonly QueuEaseDbContext db;
    private readonly TimeProvider time;
    private readonly ITicketExpiryService expiry;

    public ReportService(QueuEaseDbContext db, TimeProvider time, ITicketExpiryService expiry)
    {
        this.db = db;
        this.time = time;
        this.expiry = expiry;
    }

    public async Task<OverviewDto?> GetOverviewAsync(string managerId)
    {
        var location = await db.Users
            .Where(u => u.Id == managerId && u.LocationId != null)
            .Select(u => new { u.Location!.Id, u.Location.Name })
            .FirstOrDefaultAsync();
        if (location == null)
        {
            return null;
        }

        await expiry.ExpireOldTicketsAsync(location.Id);

        var today = SofiaTime.DateOf(time.GetUtcNow().UtcDateTime);
        var tickets = await ToRows(db.Tickets.Where(t => t.LocationId == location.Id && t.IssueDate == today)).ToListAsync();
        var counters = await CounterAdminService.ToRows(
            db.Counters.Where(c => c.LocationId == location.Id && c.IsActive)).ToListAsync();

        return new OverviewDto(
            location.Name,
            ReportCalculator.Summarize(tickets),
            await db.Tickets.CountAsync(t => t.LocationId == location.Id && t.Status == TicketStatus.Waiting),
            counters.Count(c => c.EmployeeName != null),
            counters.Count,
            ReportCalculator.CountByHour(tickets),
            tickets.GroupBy(t => t.ServiceName)
                .Select(g => new CountDto(g.Key, g.Count()))
                .OrderByDescending(c => c.Count)
                .ToList(),
            counters);
    }

    public async Task<ReportDto> GetReportAsync(string userId, ReportFilter filter)
    {
        filter = Normalize(filter);
        var locations = await LocationsOfAsync(userId);
        var tickets = await ToRows(Filter(locations, filter)).ToListAsync();

        return new ReportDto(
            filter,
            ReportCalculator.Summarize(tickets),
            ReportCalculator.GroupBy(tickets, t => t.IssueDate, date => date.ToString("dd.MM")),
            ReportCalculator.GroupBy(tickets, t => t.ServiceName, name => name),
            ReportCalculator.GroupBy(tickets.Where(t => t.EmployeeName != null), t => t.EmployeeName!, name => name),
            tickets.OrderByDescending(t => t.IssuedAt).Take(LatestTicketsShown).ToList(),
            await locations.OrderBy(l => l.Name)
                .Select(l => new OptionDto(l.Id.ToString(), l.Name)).ToListAsync(),
            await db.Services.Where(s => locations.Any(l => l.Id == s.LocationId))
                .OrderBy(s => s.Name).Select(s => new OptionDto(s.Id.ToString(), s.Name)).ToListAsync(),
            await db.UsersInRole(RoleSeed.Employee).Where(u => locations.Any(l => l.Id == u.LocationId))
                .OrderBy(u => u.FullName).Select(u => new OptionDto(u.Id, u.FullName)).ToListAsync());
    }

    public async Task<byte[]> ExportCsvAsync(string userId, ReportFilter filter)
    {
        var locations = await LocationsOfAsync(userId);
        var tickets = await ToRows(Filter(locations, Normalize(filter))).ToListAsync();
        return TicketCsv.Build(tickets.OrderBy(t => t.IssuedAt));
    }

    public async Task<TicketHistoryDto?> GetTicketHistoryAsync(string userId, int ticketId)
    {
        var locations = await LocationsOfAsync(userId);
        var ticket = await ToRows(db.Tickets.Where(t => t.Id == ticketId && locations.Any(l => l.Id == t.LocationId)))
            .FirstOrDefaultAsync();
        if (ticket == null)
        {
            return null;
        }

        var events = await db.TicketEvents
            .Where(e => e.TicketId == ticketId)
            .OrderBy(e => e.OccurredAt)
            .ThenBy(e => e.Id)
            .Select(e => new TicketEventDto(
                e.Type,
                SofiaTime.ToLocal(e.OccurredAt),
                e.FromService!.Name,
                e.ToService!.Name,
                e.Employee!.FullName))
            .ToListAsync();

        return new TicketHistoryDto(ticket, events);
    }

    // A manager: the own location. An administrator: all locations of the organization. Anyone else: nothing.
    private async Task<IQueryable<Location>> LocationsOfAsync(string userId)
    {
        if (await db.LocationIdOfAsync(userId) is int locationId)
        {
            return db.Locations.Where(l => l.Id == locationId);
        }

        if (await db.OrganizationIdOfAsync(userId) is int organizationId)
        {
            return db.Locations.Where(l => l.OrganizationId == organizationId);
        }

        return db.Locations.Where(l => false);
    }

    private IQueryable<Ticket> Filter(IQueryable<Location> locations, ReportFilter filter)
    {
        return db.Tickets.Where(t =>
            locations.Any(l => l.Id == t.LocationId)
            && t.IssueDate >= filter.From
            && t.IssueDate <= filter.To
            && (filter.LocationId == null || t.LocationId == filter.LocationId)
            && (filter.ServiceId == null || t.ServiceId == filter.ServiceId)
            && (filter.EmployeeId == null || t.EmployeeId == filter.EmployeeId));
    }

    // Swapped dates are put in order, and one report covers at most a year.
    private static ReportFilter Normalize(ReportFilter filter)
    {
        var (from, to) = filter.From <= filter.To ? (filter.From, filter.To) : (filter.To, filter.From);
        if (to.DayNumber - from.DayNumber >= MaxDays)
        {
            from = to.AddDays(1 - MaxDays);
        }

        return filter with { From = from, To = to, EmployeeId = string.IsNullOrEmpty(filter.EmployeeId) ? null : filter.EmployeeId };
    }

    private static IQueryable<TicketRowDto> ToRows(IQueryable<Ticket> tickets)
    {
        return tickets.Select(t => new TicketRowDto(
            t.Id,
            t.DisplayNumber,
            t.IssueDate,
            t.Location.Name,
            t.Service.Name,
            t.Status,
            t.IssuedAt,
            t.Events.Where(e => e.Type == TicketEventType.Called)
                .OrderBy(e => e.OccurredAt)
                .Select(e => (DateTime?)e.OccurredAt)
                .FirstOrDefault(),
            t.ServiceStartedAt,
            t.CompletedAt,
            t.Counter!.Name,
            t.Employee!.FullName));
    }
}
