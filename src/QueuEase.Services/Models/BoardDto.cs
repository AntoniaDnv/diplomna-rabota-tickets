namespace QueuEase.Services.Models;

// The waiting-room screen: only ticket numbers, counter names and counts – no personal data (spec 5.4).
public record BoardDto(string LocationName, IReadOnlyList<BoardCallDto> RecentCalls, IReadOnlyList<QueueCountDto> Queues);

public record BoardCallDto(string DisplayNumber, string CounterName);
