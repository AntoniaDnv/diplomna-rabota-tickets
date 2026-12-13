using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;

namespace QueuEase.Services.Identity;

// Program.cs turns on SignIn.RequireConfirmedAccount, so Identity asks this class
// "may this user sign in?" before every login. By default Identity would ask
// "is the e-mail confirmed?"; QueuEase asks "has the account been approved?" (spec 5.3),
// and whether the organization and the location are still active.
public class ApprovedUserConfirmation : IUserConfirmation<ApplicationUser>
{
    private readonly QueuEaseDbContext db;

    public ApprovedUserConfirmation(QueuEaseDbContext db)
    {
        this.db = db;
    }

    public Task<bool> IsConfirmedAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        return db.Users.AnyAsync(u => u.Id == user.Id
            && u.IsApproved
            && (u.OrganizationId == null || u.Organization!.Status == OrganizationStatus.Active)
            && (u.LocationId == null || u.Location!.IsActive));
    }
}
