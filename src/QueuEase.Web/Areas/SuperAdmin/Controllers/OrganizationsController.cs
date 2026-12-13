using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Enums;
using QueuEase.Data.Seeding;
using QueuEase.Services.Contracts;
using QueuEase.Web.Controllers;
using QueuEase.Web.ViewModels;

namespace QueuEase.Web.Areas.SuperAdmin.Controllers;

[Area("SuperAdmin")]
[Authorize(Roles = RoleSeed.SuperAdmin)]
public class OrganizationsController : StaffControllerBase
{
    private readonly IOrganizationService organizationService;

    public OrganizationsController(IOrganizationService organizationService)
    {
        this.organizationService = organizationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(OrganizationStatus? status, string? search)
    {
        return View(new OrganizationsViewModel
        {
            Status = status,
            Search = search,
            Organizations = await organizationService.GetAllAsync(status, search),
        });
    }

    [HttpPost]
    public async Task<IActionResult> Activate(int id)
    {
        return Done(await organizationService.ActivateAsync(id), "Организацията е активна.");
    }

    [HttpPost]
    public async Task<IActionResult> Suspend(int id)
    {
        return Done(await organizationService.SuspendAsync(id), "Организацията е спряна.");
    }
}
