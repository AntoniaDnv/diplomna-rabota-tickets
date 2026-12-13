using QueuEase.Data.Enums;

namespace QueuEase.Services.Models;

// From and To are Sofia dates, both included. Empty filters mean "all".
public record ReportFilter(DateOnly From, DateOnly To, int? LocationId = null, int? ServiceId = null, string? EmployeeId = null);

// One ticket in a report. All times are UTC. FirstCalledAt comes from the history,
// because Ticket.CalledAt is overwritten when a redirected ticket is called again.
public record TicketRowDto(
    int Id,
    string DisplayNumber,
    DateOnly IssueDate,
    string LocationName,
    string ServiceName,
    TicketStatus Status,
    DateTime IssuedAt,
    DateTime? FirstCalledAt,
    DateTime? ServiceStartedAt,
    DateTime? CompletedAt,
    string? CounterName,
    string? EmployeeName)
{
    // Every ticket is issued and queued at the same moment, so this is "first call minus QueuedAt" (spec 10.4).
    public double? WaitMinutes => (FirstCalledAt - IssuedAt)?.TotalMinutes;

    public double? ServiceMinutes => (CompletedAt - ServiceStartedAt)?.TotalMinutes;
}

public record ReportSummaryDto(
    int Issued,
    int Completed,
    int NoShow,
    int Expired,
    double? AverageWaitMinutes,
    double? AverageServiceMinutes);

public record ReportGroupDto(string Name, ReportSummaryDto Summary);

public record OptionDto(string Value, string Text);

public record ReportDto(
    ReportFilter Filter,
    ReportSummaryDto Summary,
    IReadOnlyList<ReportGroupDto> ByDay,
    IReadOnlyList<ReportGroupDto> ByService,
    IReadOnlyList<ReportGroupDto> ByEmployee,
    IReadOnlyList<TicketRowDto> LatestTickets,
    IReadOnlyList<OptionDto> Locations,
    IReadOnlyList<OptionDto> Services,
    IReadOnlyList<OptionDto> Employees);

public record OverviewDto(
    string LocationName,
    ReportSummaryDto Today,
    int Waiting,
    int OpenCounters,
    int ActiveCounters,
    IReadOnlyList<CountDto> ByHour,
    IReadOnlyList<CountDto> ByService,
    IReadOnlyList<CounterRowDto> Counters);

public record CountDto(string Label, int Count);

public record TicketHistoryDto(TicketRowDto Ticket, IReadOnlyList<TicketEventDto> Events);

public record TicketEventDto(
    TicketEventType Type,
    DateTime OccurredAtLocal,
    string? FromService,
    string? ToService,
    string? EmployeeName);
