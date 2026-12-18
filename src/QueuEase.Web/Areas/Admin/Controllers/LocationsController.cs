using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Seeding;
using QueuEase.Services.Contracts;
using QueuEase.Web.Controllers;
using QueuEase.Web.ViewModels;

namespace QueuEase.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleSeed.Admin)]
public class LocationsController : StaffControllerBase
{
    private readonly ILocationAdminService locationService;

    public LocationsController(ILocationAdminService locationService)
    {
        this.locationService = locationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await locationService.GetAllAsync(UserId));
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Edit", new LocationFormViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Create(LocationFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View("Edit", model);
        }

        return Done(
            await locationService.CreateAsync(UserId, model.Name, model.Address),
            "Обектът е създаден. Добавете управител, който да настрои услугите и гишетата.");
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var location = await locationService.GetAsync(UserId, id);
        return location == null
            ? NotFound()
            : View(new LocationFormViewModel { Id = id, Name = location.Name, Address = location.Address });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, LocationFormViewModel model)
    {
        model.Id = id;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        return Done(await locationService.UpdateAsync(UserId, id, model.Name, model.Address), "Промените са запазени.");
    }

    [HttpPost]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        return Done(
            await locationService.SetActiveAsync(UserId, id, isActive),
            isActive ? "Обектът е активен." : "Обектът е деактивиран.");
    }
}
