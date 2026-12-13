using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Services.Models;

namespace QueuEase.Web.Controllers;

// What the controllers for logged-in users share.
public abstract class StaffControllerBase : Controller
{
    // From the login cookie, never from the form or the URL.
    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Every action button ends the same way: a message, then back to the list (Post/Redirect/Get).
    protected IActionResult Done(OperationResult result, string successMessage, string action = "Index")
    {
        if (result.Succeeded)
        {
            TempData["Message"] = successMessage;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return RedirectToAction(action);
    }
}
