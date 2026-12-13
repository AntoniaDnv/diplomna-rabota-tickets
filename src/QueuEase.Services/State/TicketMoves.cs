using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;

namespace QueuEase.Services.State;

// Changes shared by the employee's workplace and the manager's screens.
// The methods only prepare the changes; the caller saves them in one transaction.
internal static class TicketMoves
{
    // Called or InService at this counter; the database allows at most one.
    public static IQueryable<Ticket> ActiveTicketsOf(QueuEaseDbContext db, int counterId)
    {
        return db.Tickets.Where(t => t.CounterId == counterId
            && (t.Status == TicketStatus.Called || t.Status == TicketStatus.InService));
    }

    // Back to Waiting, free of the counter and the employee. QueuedAt is not touched: the place is kept.
    public static void FreeFromCounter(Ticket ticket)
    {
        TicketStateMachine.EnsureCanMove(ticket.Status, TicketStatus.Waiting);
        ticket.Status = TicketStatus.Waiting;
        ticket.CounterId = null;
        ticket.EmployeeId = null;
        ticket.ServiceStartedAt = null;
    }

    public static void ReturnToQueue(Ticket ticket, string actorId, DateTime now)
    {
        FreeFromCounter(ticket);
        ticket.Events.Add(new TicketEvent { Type = TicketEventType.ReturnedToQueue, EmployeeId = actorId, OccurredAt = now });
    }

    // Closing, forced release and deactivation of a counter do the same thing (spec 7):
    // the active ticket goes back to the queue and the counter has no employee.
    public static async Task ReleaseCounterAsync(QueuEaseDbContext db, Counter counter, string actorId, DateTime now)
    {
        var ticket = await ActiveTicketsOf(db, counter.Id).FirstOrDefaultAsync();
        if (ticket != null)
        {
            ReturnToQueue(ticket, actorId, now);
        }

        counter.CurrentEmployeeId = null;
    }
}
