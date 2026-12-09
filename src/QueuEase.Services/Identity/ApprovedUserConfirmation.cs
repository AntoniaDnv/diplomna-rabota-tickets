using Microsoft.AspNetCore.Identity;
using QueuEase.Data.Entities;

namespace QueuEase.Services.Identity;

// Program.cs turns on SignIn.RequireConfirmedAccount, so Identity asks this class
// "may this user sign in?" before every login. By default Identity would ask
// "is the e-mail confirmed?"; QueuEase asks "has the account been approved?" (spec 5.3).
public class ApprovedUserConfirmation : IUserConfirmation<ApplicationUser>
{
    public Task<bool> IsConfirmedAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        return Task.FromResult(user.IsApproved);
    }
}
