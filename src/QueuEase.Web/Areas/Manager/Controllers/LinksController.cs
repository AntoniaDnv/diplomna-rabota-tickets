using Microsoft.AspNetCore.Mvc;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;
using QueuEase.Web.ViewModels;

namespace QueuEase.Web.Areas.Manager.Controllers;

// The kiosk and board links of the manager's location. The manager opens them once
// on the kiosk tablet and on the waiting-room screen (spec 5.4).
public class LinksController : ManagerControllerBase
{
    private readonly ILocationService locationService;

    public LinksController(ILocationService locationService)
    {
        this.locationService = locationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var links = await locationService.GetLinksForUserAsync(UserId);
        if (links == null)
        {
            return NotFound();
        }

        ViewData["BaseUrl"] = $"{Request.Scheme}://{Request.Host}";
        return View(links);
    }

    [HttpPost]
    public async Task<IActionResult> Regenerate(LocationKey key)
    {
        return Done(await locationService.RegenerateAsync(UserId, key), "Създаден е нов ключ. Старият вече не работи.");
    }

    [HttpPost]
    public async Task<IActionResult> Settings(LocationSettingsViewModel model)
    {
        return Done(
            await locationService.SaveSettingsAsync(UserId, model.AutoPrint, model.TicketExpiryHours),
            "Настройките са запазени.");
    }
}
