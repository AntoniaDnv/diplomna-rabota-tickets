using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using QueuEase.Data.Entities;

namespace QueuEase.Web.Security;

// Adds two facts about the user to the login cookie, so the pages do not ask the database for them every time.
public class QueuEaseClaimsFactory : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
{
    public const string FullName = "full_name";
    public const string MustChangePassword = "must_change_password";

    public QueuEaseClaimsFactory(
        UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, IOptions<IdentityOptions> options)
        : base(userManager, roleManager, options)
    {
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(FullName, user.FullName));

        if (user.MustChangePassword)
        {
            identity.AddClaim(new Claim(MustChangePassword, "true"));
        }

        return identity;
    }
}
