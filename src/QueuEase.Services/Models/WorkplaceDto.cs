using QueuEase.Data.Enums;

namespace QueuEase.Services.Models;

// Everything the employee's screen needs. CounterName is null while the employee has no open counter;
// then FreeCounters lists the counters they can open.
public record WorkplaceDto(
    string? CounterName,
    ActiveTicketDto? ActiveTicket,
    IReadOnlyList<QueueCountDto> Queues,
    IReadOnlyList<FreeCounterDto> FreeCounters)
{
    public bool HasCounter => CounterName != null;
}

public record ActiveTicketDto(string DisplayNumber, string ServiceName, TicketStatus Status);

public record QueueCountDto(string ServiceName, string Prefix, int Waiting);

public record FreeCounterDto(int Id, string Name);
