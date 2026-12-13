using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Services.Contracts;
using QueuEase.Services.State;

namespace QueuEase.Services.Implementations;

public class TicketExpiryService : ITicketExpiryService
{
    private readonly QueuEaseDbContext db;
    private readonly TimeProvider time;

    public TicketExpiryService(QueuEaseDbContext db, TimeProvider time)
    {
        this.db = db;
        this.time = time;
    }

    public async Task ExpireOldTicketsAsync(int locationId)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var hours = await db.Locations.Where(l => l.Id == locationId).Select(l => l.TicketExpiryHours).FirstAsync();
        var limit = now.AddHours(-hours);

        // By age, not by date: a ticket taken at 23:55 is still valid after midnight.
        var oldTickets = await db.Tickets
            .Where(t => t.LocationId == locationId
                && t.IssuedAt < limit
                && (t.Status == TicketStatus.Waiting || t.Status == TicketStatus.Called || t.Status == TicketStatus.InService))
            .ToListAsync();

        if (oldTickets.Count == 0)
        {
            return;
        }

        foreach (var ticket in oldTickets)
        {
            TicketStateMachine.EnsureCanMove(ticket.Status, TicketStatus.Expired);
            ticket.Status = TicketStatus.Expired;
            ticket.Events.Add(new TicketEvent { Type = TicketEventType.Expired, OccurredAt = now });
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed one of them at the same moment. Nothing was saved;
            // the next action in the location tries again.
            db.ChangeTracker.Clear();
        }
    }
}
