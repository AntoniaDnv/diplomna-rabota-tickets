using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Entities;
using QueuEase.Web.ViewModels;

namespace QueuEase.Web.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> signInManager;

    public AccountController(SignInManager<ApplicationUser> signInManager)
    {
        this.signInManager = signInManager;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // isPersistent: false - the cookie is deleted when the browser closes (reception computers are shared).
        // lockoutOnFailure: true - wrong passwords count towards the lockout set in Program.cs.
        var result = await signInManager.PasswordSignInAsync(
            model.Email, model.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            // Only addresses inside this site: otherwise a crafted link could send the user
            // to a fake site right after a real login (open redirect).
            if (Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToAction("Index", "Home");
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Твърде много неуспешни опити. Опитайте отново след 5 минути.");
        }
        else
        {
            // Wrong e-mail, wrong password and "not approved yet" get the same message,
            // so nobody can find out which e-mails have accounts.
            ModelState.AddModelError(string.Empty, "Невалиден имейл или парола, или акаунтът още не е одобрен.");
        }

        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
