using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;

namespace QueuEase.Services.Common;

// Every screen finds "my location" and "my organization" from the logged-in user, never from the URL.
// This is what keeps one organization away from the data of another (spec 5.1).
internal static class UserQueries
{
    public static Task<int?> LocationIdOfAsync(this QueuEaseDbContext db, string userId)
    {
        return db.Users.Where(u => u.Id == userId).Select(u => u.LocationId).FirstOrDefaultAsync();
    }

    public static Task<int?> OrganizationIdOfAsync(this QueuEaseDbContext db, string userId)
    {
        return db.Users.Where(u => u.Id == userId).Select(u => u.OrganizationId).FirstOrDefaultAsync();
    }

    public static IQueryable<ApplicationUser> UsersInRole(this QueuEaseDbContext db, string role)
    {
        return from user in db.Users
               join link in db.UserRoles on user.Id equals link.UserId
               join r in db.Roles on link.RoleId equals r.Id
               where r.Name == role
               select user;
    }

    // Identity compares this stamp with the one in the login cookie every minute (Program.cs).
    // A new stamp therefore logs the users out everywhere.
    public static Task SignOutEverywhereAsync(this IQueryable<ApplicationUser> users)
    {
        var stamp = Guid.NewGuid().ToString();
        return users.ExecuteUpdateAsync(s => s.SetProperty(u => u.SecurityStamp, stamp));
    }
}
