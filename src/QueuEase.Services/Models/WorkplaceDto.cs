using QueuEase.Data.Enums;

namespace QueuEase.Services.Models;

// Everything the employee's screen needs. CounterName is null while the employee has no open counter;
// then FreeCounters lists the counters they can open.
// ServedToday and NoShowsToday count today's tickets at this counter (Sofia day).
public record WorkplaceDto(
    string EmployeeName,
    string? CounterName,
    ActiveTicketDto? ActiveTicket,
    IReadOnlyList<QueueCountDto> Queues,
    IReadOnlyList<FreeCounterDto> FreeCounters,
    IReadOnlyList<ServiceOptionDto> Services,
    int ServedToday,
    int NoShowsToday)
{
    public bool HasCounter => CounterName != null;

    public int WaitingTotal => Queues.Sum(q => q.Waiting);
}

// WaitedMinutes = from joining the queue until being called.
public record ActiveTicketDto(string DisplayNumber, int ServiceId, string ServiceName, string Prefix, TicketStatus Status, int WaitedMinutes);

public record QueueCountDto(string ServiceName, string Prefix, int Waiting);

public record FreeCounterDto(int Id, string Name);

// A service the employee can redirect to or issue a ticket for.
public record ServiceOptionDto(int Id, string Name, string Prefix);
