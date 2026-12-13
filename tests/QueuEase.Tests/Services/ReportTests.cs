using System.Text;
using QueuEase.Data.Enums;
using QueuEase.Services.Common;
using QueuEase.Services.Models;

namespace QueuEase.Tests.Services;

public class ReportTests
{
    private static readonly DateTime Issued = new(2026, 12, 10, 7, 0, 0, DateTimeKind.Utc); // 09:00 in Sofia

    private static TicketRowDto Ticket(TicketStatus status, int? waited, int? served, string service = "Каса", string? employee = null) =>
        new(1, "A001", new DateOnly(2026, 12, 10), "Обект", service, status, Issued,
            waited == null ? null : Issued.AddMinutes(waited.Value),
            served == null ? null : Issued.AddMinutes(waited!.Value),
            served == null ? null : Issued.AddMinutes(waited!.Value + served.Value),
            "Гише 1", employee);

    [Fact]
    public void Summary_AveragesOnlyTheTicketsThatHaveTheTime()
    {
        var summary = ReportCalculator.Summarize(
        [
            Ticket(TicketStatus.Completed, waited: 10, served: 4),
            Ticket(TicketStatus.Completed, waited: 20, served: 8),
            Ticket(TicketStatus.NoShow, waited: 30, served: null),
            Ticket(TicketStatus.Expired, waited: null, served: null),
        ]);

        Assert.Equal(new ReportSummaryDto(4, 2, 1, 1, 20, 6), summary);
    }

    [Fact]
    public void Summary_OfNoTickets_HasNoAverages()
    {
        Assert.Equal(new ReportSummaryDto(0, 0, 0, 0, null, null), ReportCalculator.Summarize([]));
    }

    [Fact]
    public void Groups_AreSortedAndCounted()
    {
        var groups = ReportCalculator.GroupBy(
            [Ticket(TicketStatus.Waiting, null, null, "Каса"), Ticket(TicketStatus.Waiting, null, null, "Архив"), Ticket(TicketStatus.Waiting, null, null, "Каса")],
            t => t.ServiceName,
            name => name);

        Assert.Equal([("Архив", 1), ("Каса", 2)], groups.Select(g => (g.Name, g.Summary.Issued)));
    }

    [Fact]
    public void Csv_HasBomSemicolonsAndSofiaTime()
    {
        var file = TicketCsv.Build([Ticket(TicketStatus.Completed, 10, 4, employee: "Иван Иванов")]);

        Assert.Equal(Encoding.UTF8.GetPreamble(), file[..3]);
        var lines = Encoding.UTF8.GetString(file[3..]).Split("\r\n");
        Assert.StartsWith("Дата;Номер;Обект", lines[0]);
        Assert.Equal("10.12.2026;A001;Обект;Каса;Приключен;09:00;09:10;09:10;09:14;10;4;Гише 1;Иван Иванов", lines[1]);
    }

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("Каса; архив", "\"Каса; архив\"")]
    [InlineData("\"Каса\"", "\"\"\"Каса\"\"\"")]
    [InlineData("Каса", "Каса")]
    [InlineData(null, "")]
    public void Csv_EscapesFormulasAndSeparators(string? value, string expected)
    {
        Assert.Equal(expected, TicketCsv.Escape(value));
    }
}
