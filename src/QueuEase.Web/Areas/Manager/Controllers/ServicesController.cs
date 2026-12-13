using Microsoft.AspNetCore.Mvc;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;
using QueuEase.Web.ViewModels;

namespace QueuEase.Web.Areas.Manager.Controllers;

public class ServicesController : ManagerControllerBase
{
    private readonly IServiceAdminService serviceAdmin;

    public ServicesController(IServiceAdminService serviceAdmin)
    {
        this.serviceAdmin = serviceAdmin;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await serviceAdmin.GetAllAsync(UserId));
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Edit", new ServiceFormViewModel());
    }

    [HttpPost]
    public Task<IActionResult> Create(ServiceFormViewModel model)
    {
        return SaveAsync(model, input => serviceAdmin.CreateAsync(UserId, input), "Услугата е създадена. Добавете я към гише.");
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var service = await serviceAdmin.GetAsync(UserId, id);
        if (service == null)
        {
            return NotFound();
        }

        return View(new ServiceFormViewModel
        {
            Id = id,
            Name = service.Name,
            NameEn = service.NameEn,
            Prefix = service.Prefix,
            PrefixIsLocked = service.HasTickets,
        });
    }

    [HttpPost]
    public Task<IActionResult> Edit(int id, ServiceFormViewModel model)
    {
        model.Id = id;
        return SaveAsync(model, input => serviceAdmin.UpdateAsync(UserId, id, input), "Промените са запазени.");
    }

    [HttpPost]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        return Done(
            await serviceAdmin.SetActiveAsync(UserId, id, isActive),
            isActive ? "Услугата е активна." : "Услугата е деактивирана. Чакащите ще бъдат обслужени.");
    }

    private async Task<IActionResult> SaveAsync(
        ServiceFormViewModel model, Func<ServiceInputDto, Task<OperationResult>> save, string message)
    {
        if (ModelState.IsValid)
        {
            var result = await save(new ServiceInputDto(model.Name, model.NameEn, model.Prefix));
            if (result.Succeeded)
            {
                return Done(result, message);
            }

            ModelState.AddModelError(string.Empty, result.Error!);
        }

        return View("Edit", model);
    }
}
