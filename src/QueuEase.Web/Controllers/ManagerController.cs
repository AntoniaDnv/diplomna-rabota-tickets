using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Seeding;
using QueuEase.Services.Contracts;

namespace QueuEase.Web.Controllers;

[Authorize(Roles = RoleSeed.Manager)]
public class ManagerController : Controller
{
    private readonly ILocationService locationService;

    public ManagerController(ILocationService locationService)
    {
        this.locationService = locationService;
    }

    // The kiosk and board links of the manager's location. The manager opens them once
    // on the kiosk tablet and on the waiting-room screen (spec 5.4).
    [HttpGet]
    public async Task<IActionResult> Links()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var links = await locationService.GetLinksForUserAsync(userId);
        if (links == null)
        {
            return NotFound();
        }

        ViewData["BaseUrl"] = $"{Request.Scheme}://{Request.Host}";
        return View(links);
    }
}
