using System.Globalization;
using System.Text;
using QueuEase.Services.Models;

namespace QueuEase.Services.Common;

// The report as a CSV file that Excel with Bulgarian settings opens correctly:
// UTF-8 with BOM (otherwise the Cyrillic is broken) and ";" between the cells.
public static class TicketCsv
{
    private static readonly string[] Header =
    [
        "Дата", "Номер", "Обект", "Услуга", "Състояние", "Издаден", "Извикан", "Начало", "Край",
        "Чакане (мин)", "Обслужване (мин)", "Гише", "Служител"
    ];

    public static byte[] Build(IEnumerable<TicketRowDto> tickets)
    {
        var text = new StringBuilder();
        AppendRow(text, Header);

        foreach (var ticket in tickets)
        {
            AppendRow(text,
            [
                ticket.IssueDate.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
                ticket.DisplayNumber,
                ticket.LocationName,
                ticket.ServiceName,
                DisplayText.Of(ticket.Status),
                Time(ticket.IssuedAt),
                Time(ticket.FirstCalledAt),
                Time(ticket.ServiceStartedAt),
                Time(ticket.CompletedAt),
                Minutes(ticket.WaitMinutes),
                Minutes(ticket.ServiceMinutes),
                ticket.CounterName,
                ticket.EmployeeName,
            ]);
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    // Excel runs a cell that starts with = + - or @ as a formula (CSV injection).
    // An employee could register with such a name, so an apostrophe turns it into plain text.
    public static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if ("=+-@\t\r".Contains(value[0]))
        {
            value = "'" + value;
        }

        return value.IndexOfAny([';', '"', '\n', '\r']) >= 0
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }

    private static void AppendRow(StringBuilder text, IEnumerable<string?> cells)
    {
        text.Append(string.Join(';', cells.Select(Escape))).Append("\r\n");
    }

    private static string? Time(DateTime? utc)
    {
        return utc == null ? null : SofiaTime.ToLocal(utc.Value).ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    private static string? Minutes(double? minutes)
    {
        return minutes?.ToString("0", CultureInfo.InvariantCulture);
    }
}
