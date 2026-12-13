using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Data.Seeding;
using QueuEase.Services.Common;
using QueuEase.Services.Implementations;

namespace QueuEase.Services.Seeding;

// Invented tickets for the last two weeks, so the reports of the demo location are not empty (spec 11.2).
// Runs once, and only when demo data is turned on.
public static class DemoHistorySeeder
{
    public const int Days = 14;

    public static async Task SeedAsync(QueuEaseDbContext db, DateTime nowUtc)
    {
        var today = SofiaTime.DateOf(nowUtc);
        var location = await db.Locations
            .Include(l => l.Services)
            .Include(l => l.Counters).ThenInclude(c => c.CounterServices)
            .FirstAsync(l => l.Organization.Name == DemoDataSeeder.OrganizationName);

        // Tickets older than 10 days: the history is already there, or the location has a real one.
        var limit = today.AddDays(-10);
        if (await db.Tickets.AnyAsync(t => t.LocationId == location.Id && t.IssueDate < limit))
        {
            return;
        }

        var employeeIds = await db.Users
            .Where(u => u.LocationId == location.Id && u.Email!.StartsWith("employee") && u.Email.EndsWith(DemoUserSeeder.EmailDomain))
            .OrderBy(u => u.Email)
            .Select(u => u.Id)
            .ToListAsync();
        if (employeeIds.Count == 0)
        {
            return;
        }

        var daysWithTickets = await db.Tickets
            .Where(t => t.LocationId == location.Id)
            .Select(t => t.IssueDate)
            .Distinct()
            .ToListAsync();

        // A fixed seed gives the same numbers on every computer.
        var random = new Random(2026);

        for (var daysAgo = Days; daysAgo >= 1; daysAgo--)
        {
            var date = today.AddDays(-daysAgo);
            if (date.DayOfWeek == DayOfWeek.Sunday || daysWithTickets.Contains(date))
            {
                continue;
            }

            foreach (var service in location.Services.Where(s => s.IsActive))
            {
                var counters = location.Counters.Where(c => c.CounterServices.Any(cs => cs.ServiceId == service.Id)).ToList();
                if (counters.Count > 0)
                {
                    AddTickets(db, random, service, counters, employeeIds, date);
                }
            }
        }

        await db.SaveChangesAsync();
    }

    private static void AddTickets(
        QueuEaseDbContext db, Random random, Service service, List<Counter> counters, List<string> employeeIds, DateOnly date)
    {
        // Sofia working day: 08:00 - 16:00.
        var opening = SofiaTime.DayInUtc(date).StartUtc.AddHours(8);
        var issueTimes = Enumerable.Range(0, random.Next(5, 13))
            .Select(_ => opening.AddMinutes(random.Next(0, 8 * 60)))
            .Order()
            .ToList();

        for (var i = 0; i < issueTimes.Count; i++)
        {
            var issued = issueTimes[i];
            var called = issued.AddMinutes(random.Next(2, 26));
            var started = called.AddMinutes(1);
            var completed = started.AddMinutes(random.Next(3, 15));
            var isNoShow = random.Next(12) == 0;
            var employeeId = employeeIds[random.Next(employeeIds.Count)];

            var ticket = new Ticket
            {
                LocationId = service.LocationId,
                ServiceId = service.Id,
                IssuedServiceId = service.Id,
                IssueDate = date,
                SequenceNumber = i + 1,
                DisplayNumber = TicketService.FormatDisplayNumber(service.Prefix, i + 1),
                Status = isNoShow ? TicketStatus.NoShow : TicketStatus.Completed,
                Source = TicketSource.Kiosk,
                CounterId = counters[random.Next(counters.Count)].Id,
                EmployeeId = employeeId,
                IssuedAt = issued,
                QueuedAt = issued,
                CalledAt = called,
                ServiceStartedAt = isNoShow ? null : started,
                CompletedAt = isNoShow ? null : completed,
            };

            ticket.Events.Add(new TicketEvent { Type = TicketEventType.Issued, ToServiceId = service.Id, OccurredAt = issued });
            ticket.Events.Add(new TicketEvent { Type = TicketEventType.Called, EmployeeId = employeeId, OccurredAt = called });
            if (isNoShow)
            {
                ticket.Events.Add(new TicketEvent { Type = TicketEventType.NoShow, EmployeeId = employeeId, OccurredAt = called.AddMinutes(3) });
            }
            else
            {
                ticket.Events.Add(new TicketEvent { Type = TicketEventType.ServiceStarted, EmployeeId = employeeId, OccurredAt = started });
                ticket.Events.Add(new TicketEvent { Type = TicketEventType.Completed, EmployeeId = employeeId, OccurredAt = completed });
            }

            db.Tickets.Add(ticket);
        }
    }
}
