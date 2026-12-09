using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QueuEase.Data.Entities;

namespace QueuEase.Data.Seeding;

// One approved demo account per role, so every screen can be shown right after the first start.
//
// Why not in DemoDataSeeder: a user needs UserManager (it hashes the password and fills the
// normalized fields), but DemoDataSeeder runs inside Migrate() and only has the DbContext.
// Program.cs calls this class right after Migrate(), when the demo organization already exists.
//
// The password is never in the repository: it comes from configuration (User Secrets in development).
public static class DemoUserSeeder
{
    public const string EmailDomain = "queuease.local";

    public static async Task SeedAsync(QueuEaseDbContext db, UserManager<ApplicationUser> userManager, string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Seeding:DemoPassword is empty. Set it with: " +
                "dotnet user-secrets set \"Seeding:DemoPassword\" \"<value>\" --project src/QueuEase.Web");
        }

        var demo = await db.Locations
            .Where(l => l.Organization.Name == DemoDataSeeder.OrganizationName)
            .Select(l => new { LocationId = l.Id, l.OrganizationId })
            .FirstAsync();

        // SuperAdmin: no organization. Admin: organization only. Manager and Employee: organization and location.
        await CreateAsync(userManager, password, "superadmin", "Демо Суперадминистратор", RoleSeed.SuperAdmin, null, null);
        await CreateAsync(userManager, password, "admin", "Демо Администратор", RoleSeed.Admin, demo.OrganizationId, null);
        await CreateAsync(userManager, password, "manager", "Демо Управител", RoleSeed.Manager, demo.OrganizationId, demo.LocationId);
        // Two employees, so two counters can be worked at the same time in the demo.
        await CreateAsync(userManager, password, "employee1", "Демо Служител 1", RoleSeed.Employee, demo.OrganizationId, demo.LocationId);
        await CreateAsync(userManager, password, "employee2", "Демо Служител 2", RoleSeed.Employee, demo.OrganizationId, demo.LocationId);
    }

    private static async Task CreateAsync(
        UserManager<ApplicationUser> userManager,
        string password,
        string name,
        string fullName,
        string role,
        int? organizationId,
        int? locationId)
    {
        var email = $"{name}@{EmailDomain}";

        // Already created on an earlier start.
        if (await userManager.FindByEmailAsync(email) != null)
        {
            return;
        }

        var user = new ApplicationUser
        {
            // Login looks users up by UserName, so it is the same as the e-mail.
            UserName = email,
            Email = email,
            FullName = fullName,
            OrganizationId = organizationId,
            LocationId = locationId,
            IsApproved = true,
        };

        EnsureSucceeded(await userManager.CreateAsync(user, password), email);
        EnsureSucceeded(await userManager.AddToRoleAsync(user, role), email);
    }

    // Without this check, a password that breaks the password rules would leave the demo
    // without users and nobody would notice until the login fails.
    private static void EnsureSucceeded(IdentityResult result, string email)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(" ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Could not create demo user {email}: {errors}");
        }
    }
}
