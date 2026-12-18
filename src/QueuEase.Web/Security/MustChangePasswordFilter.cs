using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace QueuEase.Web.Security;

// Runs before every action. A user with a temporary password can only open the Account pages
// (change the password, log out) until the password is changed (spec 5.3).
public class MustChangePasswordFilter : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var isAccountPage = (string?)context.RouteData.Values["controller"] == "Account";

        if (!isAccountPage && context.HttpContext.User.HasClaim(QueuEaseClaimsFactory.MustChangePassword, "true"))
        {
            context.Result = new RedirectToActionResult("ChangePassword", "Account", new { area = "" });
        }
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
