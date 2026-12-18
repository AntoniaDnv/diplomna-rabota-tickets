using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Seeding;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;
using QueuEase.Web.Controllers;
using QueuEase.Web.ViewModels;

namespace QueuEase.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleSeed.Admin)]
public class ManagersController : StaffControllerBase
{
    private readonly IStaffService staffService;
    private readonly ILocationAdminService locationService;

    public ManagersController(IStaffService staffService, ILocationAdminService locationService)
    {
        this.staffService = staffService;
        this.locationService = locationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search)
    {
        return View(new StaffListViewModel { Search = search, Staff = await staffService.GetAllAsync(UserId, search) });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return View(await WithLocationsAsync(new ManagerFormViewModel()));
    }

    [HttpPost]
    public async Task<IActionResult> Create(ManagerFormViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await staffService.CreateManagerAsync(
                UserId, model.LocationId!.Value, new NewUserDto(model.FullName, model.Email, model.Password));
            if (result.Succeeded)
            {
                return Done(result, "Управителят е създаден. Паролата се сменя при първия вход.");
            }

            ModelState.AddModelError(string.Empty, result.Error!);
        }

        return View(await WithLocationsAsync(model));
    }

    [HttpPost]
    public async Task<IActionResult> SetApproved(string id, bool isApproved)
    {
        return Done(
            await staffService.SetApprovedAsync(UserId, id, isApproved),
            isApproved ? "Акаунтът е активен." : "Акаунтът е деактивиран.");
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

    private async Task<ManagerFormViewModel> WithLocationsAsync(ManagerFormViewModel model)
    {
        model.Locations = (await locationService.GetAllAsync(UserId)).Where(l => l.IsActive).ToList();
        return model;
    }
}
