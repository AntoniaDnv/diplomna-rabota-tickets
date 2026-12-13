using Microsoft.AspNetCore.Mvc;
using QueuEase.Services.Contracts;
using QueuEase.Web.ViewModels;

namespace QueuEase.Web.Areas.Manager.Controllers;

public class EmployeesController : ManagerControllerBase
{
    private readonly IStaffService staffService;

    public EmployeesController(IStaffService staffService)
    {
        this.staffService = staffService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search)
    {
        return View(new StaffListViewModel { Search = search, Staff = await staffService.GetAllAsync(UserId, search) });
    }

    [HttpPost]
    public async Task<IActionResult> SetApproved(string id, bool isApproved)
    {
        return Done(
            await staffService.SetApprovedAsync(UserId, id, isApproved),
            isApproved ? "Служителят е одобрен и може да влиза." : "Акаунтът е деактивиран.");
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var person = await staffService.GetAsync(UserId, id);
        return person == null ? NotFound() : View(new ResetPasswordViewModel { FullName = person.FullName });
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(string id, ResetPasswordViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await staffService.ResetPasswordAsync(UserId, id, model.Password);
            if (result.Succeeded)
            {
                return Done(result, "Временната парола е зададена.");
            }

            ModelState.AddModelError(string.Empty, result.Error!);
        }

        return View(model);
    }
}
