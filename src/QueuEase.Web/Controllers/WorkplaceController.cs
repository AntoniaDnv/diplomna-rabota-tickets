using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Seeding;
using QueuEase.Services.Contracts;

namespace QueuEase.Web.Controllers;

[Authorize(Roles = RoleSeed.Employee)]
public class WorkplaceController : StaffControllerBase
{
    private readonly IWorkplaceService workplaceService;
    private readonly ITicketService ticketService;

    public WorkplaceController(IWorkplaceService workplaceService, ITicketService ticketService)
    {
        this.workplaceService = workplaceService;
        this.ticketService = ticketService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await workplaceService.GetStateAsync(UserId));
    }

    [HttpPost]
    public async Task<IActionResult> Open(int counterId)
    {
        return Done(await workplaceService.OpenCounterAsync(UserId, counterId), "Гишето е отворено.");
    }

    [HttpPost]
    public async Task<IActionResult> Close()
    {
        return Done(await workplaceService.CloseCounterAsync(UserId), "Гишето е затворено.");
    }

    [HttpPost]
    public async Task<IActionResult> CallNext()
    {
        var result = await workplaceService.CallNextAsync(UserId);
        return Done(result, $"Извикан е талон {result.Value}.");
    }

    [HttpPost]
    public async Task<IActionResult> Start()
    {
        return Done(await workplaceService.StartServiceAsync(UserId), "Обслужването започна.");
    }

    [HttpPost]
    public async Task<IActionResult> Complete()
    {
        return Done(await workplaceService.CompleteAsync(UserId), "Талонът е приключен.");
    }

    [HttpPost]
    public async Task<IActionResult> NoShow()
    {
        return Done(await workplaceService.NoShowAsync(UserId), "Талонът е отбелязан като неявил се.");
    }

    [HttpPost]
    public async Task<IActionResult> Return()
    {
        return Done(await workplaceService.ReturnToQueueAsync(UserId), "Талонът е върнат в опашката със запазено място.");
    }

    // toEndOfQueue is true for a person who pressed "Записан час" without an appointment (spec 4.2).
    [HttpPost]
    public async Task<IActionResult> Redirect(int serviceId, bool toEndOfQueue)
    {
        return Done(await workplaceService.RedirectAsync(UserId, serviceId, toEndOfQueue), "Талонът е пренасочен.");
    }

    // A ticket for a person who cannot use the kiosk.
    [HttpPost]
    public async Task<IActionResult> Issue(int serviceId)
    {
        var result = await ticketService.IssueByStaffAsync(UserId, serviceId);
        return result.Succeeded
            ? RedirectToAction(nameof(Ticket), new { id = result.Value!.Id })
            : Done(result, string.Empty);
    }

    // The issued ticket, ready for the printer of the counter.
    [HttpGet]
    public async Task<IActionResult> Ticket(int id)
    {
        var ticket = await ticketService.GetIssuedTicketForStaffAsync(UserId, id);
        return ticket == null ? NotFound() : View(ticket);
    }
}
