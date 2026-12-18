using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Seeding;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;

namespace QueuEase.Web.Controllers;

// For managers (own location) and administrators (the whole organization); ReportService decides what each may see.
[Authorize(Roles = RoleSeed.Manager + "," + RoleSeed.Admin)]
public class ReportsController : StaffControllerBase
{
    private readonly IReportService reportService;
    private readonly TimeProvider time;

    public ReportsController(IReportService reportService, TimeProvider time)
    {
        this.reportService = reportService;
        this.time = time;
    }

    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, int? locationId, int? serviceId, string? employeeId)
    {
        return View(await reportService.GetReportAsync(UserId, Filter(from, to, locationId, serviceId, employeeId)));
    }

    [HttpGet]
    public async Task<IActionResult> Csv(DateOnly? from, DateOnly? to, int? locationId, int? serviceId, string? employeeId)
    {
        var filter = Filter(from, to, locationId, serviceId, employeeId);
        var file = await reportService.ExportCsvAsync(UserId, filter);
        return File(file, "text/csv", $"queuease-{filter.From:yyyy-MM-dd}-{filter.To:yyyy-MM-dd}.csv");
    }

    // The history of one ticket: who did what and when.
    [HttpGet]
    public async Task<IActionResult> Ticket(int id)
    {
        var history = await reportService.GetTicketHistoryAsync(UserId, id);
        return history == null ? NotFound() : View(history);
    }

    // Without dates: the last 7 days.
    private ReportFilter Filter(DateOnly? from, DateOnly? to, int? locationId, int? serviceId, string? employeeId)
    {
        var today = SofiaTime.DateOf(time.GetUtcNow().UtcDateTime);
        var last = to ?? today;
        return new ReportFilter(from ?? last.AddDays(-6), last, locationId, serviceId, employeeId);
    }
}
