using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QueuEase.Services.Contracts;

namespace QueuEase.Web.Controllers;

// Public pages, no login: the long random token in the URL is the key (spec 5.4).
[Route("kiosk/{token}")]
public class KioskController : Controller
{
    private readonly ITicketService ticketService;

    public KioskController(ITicketService ticketService)
    {
        this.ticketService = ticketService;
    }

    // GET /kiosk/{token} – the service buttons.
    [HttpGet("")]
    public async Task<IActionResult> Index(string token)
    {
        var kiosk = await ticketService.GetKioskAsync(token);
        if (kiosk == null)
        {
            return NotFound();
        }

        return View(kiosk);
    }

    // POST /kiosk/{token}/issue – creates the ticket.
    [HttpPost("issue")]
    [EnableRateLimiting(RateLimitPolicies.Kiosk)]
    public async Task<IActionResult> Issue(string token, int serviceId)
    {
        var result = await ticketService.IssueAsync(token, serviceId);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { token });
        }

        // Post/Redirect/Get: the browser ends on a GET page, so refreshing it (F5)
        // shows the same ticket again instead of issuing a second one.
        return RedirectToAction(nameof(Ticket), new { token, id = result.Value!.Id });
    }

    // GET /kiosk/{token}/ticket/{id} – the issued ticket, ready to print.
    [HttpGet("ticket/{id:int}")]
    public async Task<IActionResult> Ticket(string token, int id)
    {
        var ticket = await ticketService.GetIssuedTicketAsync(token, id);
        if (ticket == null)
        {
            return NotFound();
        }

        return View(ticket);
    }
}
