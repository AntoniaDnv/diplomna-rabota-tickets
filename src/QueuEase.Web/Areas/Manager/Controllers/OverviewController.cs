using Microsoft.AspNetCore.Mvc;
using QueuEase.Services.Contracts;

namespace QueuEase.Web.Areas.Manager.Controllers;

public class OverviewController : ManagerControllerBase
{
    private readonly IReportService reportService;

    public OverviewController(IReportService reportService)
    {
        this.reportService = reportService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var overview = await reportService.GetOverviewAsync(UserId);
        return overview == null ? NotFound() : View(overview);
    }
}
