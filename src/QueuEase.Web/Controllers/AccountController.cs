using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Entities;
using QueuEase.Web.ViewModels;

namespace QueuEase.Web.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> signInManager;
    private readonly UserManager<ApplicationUser> userManager;

    public AccountController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
    {
        this.signInManager = signInManager;
        this.userManager = userManager;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Start", "Home");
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

            return RedirectToAction("Start", "Home");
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
    [Authorize]
    public async Task<IActionResult> Profile()
    {
        var user = await userManager.GetUserAsync(User);
        return user == null ? Challenge() : View(new ProfileViewModel { FullName = user.FullName, Email = user.Email! });
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var user = await userManager.GetUserAsync(User);
        if (user == null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            model.Email = user.Email!;
            return View(model);
        }

        // Only the name: the e-mail is the login and is not read from the form.
        user.FullName = model.FullName.Trim();
        await userManager.UpdateAsync(user);

        // A new cookie, because the name is stored in it.
        await signInManager.RefreshSignInAsync(user);
        TempData["Message"] = "Промените са запазени.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    [Authorize]
    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordViewModel());
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.GetUserAsync(User);
        if (user == null)
        {
            return Challenge();
        }

        if (model.NewPassword == model.CurrentPassword)
        {
            ModelState.AddModelError(nameof(model.NewPassword), "Изберете парола, различна от текущата.");
            return View(model);
        }

        // Saved together with the new password; if the password is refused, nothing is saved.
        user.MustChangePassword = false;
        var result = await userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        // Changing the password ends all sessions; this one gets a new cookie.
        await signInManager.RefreshSignInAsync(user);
        TempData["Message"] = "Паролата е сменена.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }
}
