using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Seeding;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;

namespace QueuEase.Web.Controllers;

[Authorize(Roles = RoleSeed.Employee)]
public class WorkplaceController : Controller
{
    private readonly IWorkplaceService workplaceService;

    public WorkplaceController(IWorkplaceService workplaceService)
    {
        this.workplaceService = workplaceService;
    }

    // The id of the logged-in employee, from the login cookie.
    private string EmployeeId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await workplaceService.GetStateAsync(EmployeeId));
    }

    [HttpPost]
    public async Task<IActionResult> Open(int counterId)
    {
        return Done(await workplaceService.OpenCounterAsync(EmployeeId, counterId), "Гишето е отворено.");
    }

    [HttpPost]
    public async Task<IActionResult> Close()
    {
        return Done(await workplaceService.CloseCounterAsync(EmployeeId), "Гишето е затворено.");
    }

    [HttpPost]
    public async Task<IActionResult> CallNext()
    {
        var result = await workplaceService.CallNextAsync(EmployeeId);
        return Done(result, $"Извикан е талон {result.Value}.");
    }

    [HttpPost]
    public async Task<IActionResult> Start()
    {
        return Done(await workplaceService.StartServiceAsync(EmployeeId), "Обслужването започна.");
    }

    [HttpPost]
    public async Task<IActionResult> Complete()
    {
        return Done(await workplaceService.CompleteAsync(EmployeeId), "Талонът е приключен.");
    }

    [HttpPost]
    public async Task<IActionResult> NoShow()
    {
        return Done(await workplaceService.NoShowAsync(EmployeeId), "Талонът е отбелязан като неявил се.");
    }

    // Every action ends the same way: a message, then back to the work screen (Post/Redirect/Get).
    private IActionResult Done(OperationResult result, string successMessage)
    {
        if (result.Succeeded)
        {
            TempData["Message"] = successMessage;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return RedirectToAction(nameof(Index));
    }
}
