using Microsoft.AspNetCore.Mvc;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;
using QueuEase.Web.ViewModels;

namespace QueuEase.Web.Areas.Manager.Controllers;

public class CountersController : ManagerControllerBase
{
    private readonly ICounterAdminService counterAdmin;
    private readonly IServiceAdminService serviceAdmin;

    public CountersController(ICounterAdminService counterAdmin, IServiceAdminService serviceAdmin)
    {
        this.counterAdmin = counterAdmin;
        this.serviceAdmin = serviceAdmin;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await counterAdmin.GetAllAsync(UserId));
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return View("Edit", new CounterFormViewModel { Services = await ServiceChoicesAsync([]) });
    }

    [HttpPost]
    public Task<IActionResult> Create(CounterFormViewModel model)
    {
        return SaveAsync(model, input => counterAdmin.CreateAsync(UserId, input), "Гишето е създадено.");
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var counter = await counterAdmin.GetAsync(UserId, id);
        if (counter == null)
        {
            return NotFound();
        }

        return View(new CounterFormViewModel
        {
            Id = id,
            Name = counter.Name,
            CallingMode = counter.CallingMode,
            Services = await ServiceChoicesAsync(counter.Services),
        });
    }

    [HttpPost]
    public Task<IActionResult> Edit(int id, CounterFormViewModel model)
    {
        model.Id = id;
        return SaveAsync(model, input => counterAdmin.UpdateAsync(UserId, id, input), "Промените са запазени.");
    }

    [HttpPost]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        return Done(
            await counterAdmin.SetActiveAsync(UserId, id, isActive),
            isActive ? "Гишето е активно." : "Гишето е деактивирано.");
    }

    [HttpPost]
    public async Task<IActionResult> Release(int id)
    {
        return Done(await counterAdmin.ReleaseAsync(UserId, id), "Гишето е освободено.");
    }

    private async Task<IActionResult> SaveAsync(
        CounterFormViewModel model, Func<CounterInputDto, Task<OperationResult>> save, string message)
    {
        if (ModelState.IsValid)
        {
            var chosen = model.Services
                .Where(s => s.IsSelected)
                .Select(s => new CounterServiceInputDto(s.ServiceId, s.Priority))
                .ToList();

            var result = await save(new CounterInputDto(model.Name, model.CallingMode, chosen));
            if (result.Succeeded)
            {
                return Done(result, message);
            }

            ModelState.AddModelError(string.Empty, result.Error!);
        }

        return View("Edit", model);
    }

    // All services of the location as checkboxes; the ones the counter already has are ticked.
    private async Task<List<CounterServiceChoice>> ServiceChoicesAsync(IReadOnlyList<CounterServiceDto> current)
    {
        var services = await serviceAdmin.GetAllAsync(UserId);
        return services
            .Where(s => s.IsActive || current.Any(c => c.ServiceId == s.Id))
            .Select((s, index) =>
            {
                var link = current.FirstOrDefault(c => c.ServiceId == s.Id);
                return new CounterServiceChoice
                {
                    ServiceId = s.Id,
                    Name = $"{s.Prefix} – {s.Name}",
                    IsSelected = link != null,
                    Priority = link?.Priority ?? index + 1,
                };
            })
            .ToList();
    }
}
