using QueuEase.Data.Enums;
using QueuEase.Services.Models;

namespace QueuEase.Services.Common;

// The arithmetic of the reports, without a database, so it is easy to test.
public static class ReportCalculator
{
    public static ReportSummaryDto Summarize(IEnumerable<TicketRowDto> tickets)
    {
        var all = tickets.ToList();

        return new ReportSummaryDto(
            all.Count,
            all.Count(t => t.Status == TicketStatus.Completed),
            all.Count(t => t.Status == TicketStatus.NoShow),
            all.Count(t => t.Status == TicketStatus.Expired),
            // Average of nullable numbers skips the nulls (tickets never called or never finished)
            // and is null when there is nothing to average.
            all.Average(t => t.WaitMinutes),
            all.Average(t => t.ServiceMinutes));
    }

    public static IReadOnlyList<ReportGroupDto> GroupBy<TKey>(
        IEnumerable<TicketRowDto> tickets, Func<TicketRowDto, TKey> key, Func<TKey, string> name)
    {
        return tickets
            .GroupBy(key)
            .OrderBy(g => g.Key)
            .Select(g => new ReportGroupDto(name(g.Key), Summarize(g)))
            .ToList();
    }

    // Tickets issued in each hour, from the first busy hour to the last, without gaps.
    public static IReadOnlyList<CountDto> CountByHour(IEnumerable<TicketRowDto> tickets)
    {
        var hours = tickets
            .GroupBy(t => SofiaTime.ToLocal(t.IssuedAt).Hour)
            .ToDictionary(g => g.Key, g => g.Count());

        if (hours.Count == 0)
        {
            return [];
        }

        var first = hours.Keys.Min();
        return Enumerable.Range(first, hours.Keys.Max() - first + 1)
            .Select(hour => new CountDto($"{hour:D2}:00", hours.GetValueOrDefault(hour)))
            .ToList();
    }
}
