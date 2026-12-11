using QueuEase.Data.Enums;

namespace QueuEase.Services.State;

// The only place that knows which status changes are allowed (spec 6).
// Every service asks here before it changes Ticket.Status.
public static class TicketStateMachine
{
    private static readonly Dictionary<TicketStatus, TicketStatus[]> AllowedMoves = new()
    {
        [TicketStatus.Waiting] = [TicketStatus.Called, TicketStatus.Expired],
        // Back to Waiting = redirect or "return to the queue" (also when a counter is closed).
        [TicketStatus.Called] = [TicketStatus.InService, TicketStatus.NoShow, TicketStatus.Waiting, TicketStatus.Expired],
        [TicketStatus.InService] = [TicketStatus.Completed, TicketStatus.Waiting, TicketStatus.Expired],
        // Final states: nothing can change them.
        [TicketStatus.Completed] = [],
        [TicketStatus.NoShow] = [],
        [TicketStatus.Expired] = [],
    };

    public static bool CanMove(TicketStatus from, TicketStatus to)
    {
        return AllowedMoves[from].Contains(to);
    }

    // For code paths where a forbidden move would be a programming error.
    public static void EnsureCanMove(TicketStatus from, TicketStatus to)
    {
        if (!CanMove(from, to))
        {
            throw new InvalidOperationException($"A ticket cannot move from {from} to {to}.");
        }
    }
}
