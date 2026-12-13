using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Seeding;
using QueuEase.Web.Models;

namespace QueuEase.Web.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    // The first page after login depends on the role.
    [Authorize]
    public IActionResult Start()
    {
        if (User.IsInRole(RoleSeed.SuperAdmin))
        {
            return RedirectToAction("Index", "Organizations", new { area = "SuperAdmin" });
        }

        if (User.IsInRole(RoleSeed.Admin))
        {
            return RedirectToAction("Index", "Locations", new { area = "Admin" });
        }

        if (User.IsInRole(RoleSeed.Manager))
        {
            return RedirectToAction("Index", "Overview", new { area = "Manager" });
        }

        return RedirectToAction("Index", "Workplace");
    }

    // 404, 403, 400... (UseStatusCodePagesWithReExecute in Program.cs). The failed request can be a POST
    // with a missing token, so this page must not ask for the token again.
    [IgnoreAntiforgeryToken]
    public IActionResult Status(int id)
    {
        return View(id);
    }

    // 500: an unexpected exception (UseExceptionHandler in Program.cs).
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
