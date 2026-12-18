using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;
using QueuEase.Web.ViewModels;

namespace QueuEase.Web.Controllers;

// Public registration (spec 5.3). The new accounts wait for approval.
[Route("register")]
public class SignupController : Controller
{
    private readonly IAccountService accountService;

    public SignupController(IAccountService accountService)
    {
        this.accountService = accountService;
    }

    [HttpGet("organization")]
    public IActionResult Organization()
    {
        return View(new RegisterOrganizationViewModel());
    }

    [HttpPost("organization")]
    [EnableRateLimiting(RateLimitPolicies.Signup)]
    public async Task<IActionResult> Organization(RegisterOrganizationViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await accountService.RegisterOrganizationAsync(
            model.OrganizationName, new NewUserDto(model.FullName, model.Email, model.Password));

        return Finish(result, model, "Заявката е изпратена. Ще можете да влезете, след като платформата я одобри.");
    }

    [HttpGet("employee")]
    public IActionResult Employee()
    {
        return View(new RegisterEmployeeViewModel());
    }

    [HttpPost("employee")]
    [EnableRateLimiting(RateLimitPolicies.Signup)]
    public async Task<IActionResult> Employee(RegisterEmployeeViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await accountService.RegisterEmployeeAsync(
            model.JoinCode, new NewUserDto(model.FullName, model.Email, model.Password));

        return Finish(result, model, "Регистрацията е приета. Ще можете да влезете, след като управителят я одобри.");
    }

    private IActionResult Finish(OperationResult result, object model, string message)
    {
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        TempData["Message"] = message;
        return RedirectToAction("Login", "Account");
    }
}
