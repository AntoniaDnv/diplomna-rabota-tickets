using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

// A manager sees the own location; an administrator sees every location of the organization.
public interface IReportService
{
    Task<OverviewDto?> GetOverviewAsync(string managerId);

    Task<ReportDto> GetReportAsync(string userId, ReportFilter filter);

    // The same tickets as the report, as a CSV file for Excel.
    Task<byte[]> ExportCsvAsync(string userId, ReportFilter filter);

    // null when the ticket is not in one of the user's locations.
    Task<TicketHistoryDto?> GetTicketHistoryAsync(string userId, int ticketId);
}
