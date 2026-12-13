using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Data.Seeding;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;

namespace QueuEase.Services.Implementations;

public class AccountService : IAccountService
{
    private readonly QueuEaseDbContext db;
    private readonly UserManager<ApplicationUser> userManager;
    private readonly TimeProvider time;

    public AccountService(QueuEaseDbContext db, UserManager<ApplicationUser> userManager, TimeProvider time)
    {
        this.db = db;
        this.userManager = userManager;
        this.time = time;
    }

    public async Task<OperationResult> RegisterOrganizationAsync(string organizationName, NewUserDto admin)
    {
        // UserManager saves by itself, so the three steps need one explicit transaction:
        // if the password is refused, the organization must not stay without an administrator.
        await using var transaction = await db.Database.BeginTransactionAsync();

        var organization = new Organization
        {
            Name = organizationName.Trim(),
            Status = OrganizationStatus.Pending,
            CreatedAt = time.GetUtcNow().UtcDateTime,
        };
        db.Organizations.Add(organization);
        await db.SaveChangesAsync();

        var user = NewUser(admin);
        user.OrganizationId = organization.Id;

        var result = await CreateAsync(userManager, user, admin.Password, RoleSeed.Admin);
        if (result.Succeeded)
        {
            await transaction.CommitAsync();
        }

        // Without Commit the transaction is rolled back when the method ends.
        return result;
    }

    public async Task<OperationResult> RegisterEmployeeAsync(string joinCode, NewUserDto employee)
    {
        var code = joinCode.Trim();
        var location = await db.Locations
            .Where(l => l.JoinCode == code
                && l.IsActive
                && l.Organization.Status == OrganizationStatus.Active)
            .Select(l => new { l.Id, l.OrganizationId })
            .FirstOrDefaultAsync();

        if (location == null)
        {
            return OperationResult.Failure("Невалиден код за присъединяване. Попитайте управителя на обекта.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        var user = NewUser(employee);
        user.OrganizationId = location.OrganizationId;
        user.LocationId = location.Id;

        var result = await CreateAsync(userManager, user, employee.Password, RoleSeed.Employee);
        if (result.Succeeded)
        {
            await transaction.CommitAsync();
        }

        return result;
    }

    // IsApproved stays false: somebody has to approve the account.
    internal static ApplicationUser NewUser(NewUserDto input) => new()
    {
        // Login looks users up by UserName, so it is the same as the e-mail.
        UserName = input.Email.Trim(),
        Email = input.Email.Trim(),
        FullName = input.FullName.Trim(),
    };

    // Creates the user and gives the role. The caller has an open transaction.
    internal static async Task<OperationResult> CreateAsync(
        UserManager<ApplicationUser> userManager, ApplicationUser user, string password, string role)
    {
        var created = await userManager.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            return OperationResult.Failure(Describe(created));
        }

        var added = await userManager.AddToRoleAsync(user, role);
        return added.Succeeded ? OperationResult.Success() : OperationResult.Failure(Describe(added));
    }

    // The texts come from BulgarianIdentityErrors. A used e-mail gives two errors
    // (user name and e-mail) with the same text, so duplicates are removed.
    internal static string Describe(IdentityResult result)
    {
        return string.Join(" ", result.Errors.Select(e => e.Description).Distinct());
    }
}
