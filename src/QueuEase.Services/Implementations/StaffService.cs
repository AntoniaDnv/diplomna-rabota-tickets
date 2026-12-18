using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Seeding;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;
using QueuEase.Services.State;

namespace QueuEase.Services.Implementations;

public class StaffService : IStaffService
{
    private const string NotFound = "Акаунтът не е намерен.";

    private readonly QueuEaseDbContext db;
    private readonly UserManager<ApplicationUser> userManager;
    private readonly TimeProvider time;
    private readonly IQueueNotifier notifier;

    public StaffService(
        QueuEaseDbContext db, UserManager<ApplicationUser> userManager, TimeProvider time, IQueueNotifier notifier)
    {
        this.db = db;
        this.userManager = userManager;
        this.time = time;
        this.notifier = notifier;
    }

    public async Task<IReadOnlyList<StaffRowDto>> GetAllAsync(string actorId, string? search)
    {
        var staff = await StaffOfAsync(actorId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            staff = staff.Where(u => u.FullName.Contains(text) || u.Email!.Contains(text));
        }

        // Waiting for approval first.
        return await ToRows(staff.OrderBy(u => u.IsApproved).ThenBy(u => u.FullName)).ToListAsync();
    }

    public async Task<StaffRowDto?> GetAsync(string actorId, string userId)
    {
        var staff = await StaffOfAsync(actorId);
        return await ToRows(staff.Where(u => u.Id == userId)).FirstOrDefaultAsync();
    }

    public async Task<OperationResult> CreateManagerAsync(string adminId, int locationId, NewUserDto manager)
    {
        // The location id comes from the browser, so it must belong to the administrator's organization.
        var organizationId = await db.OrganizationIdOfAsync(adminId);
        var isAllowed = await db.Locations.AnyAsync(l => l.Id == locationId && l.OrganizationId == organizationId);
        if (!isAllowed)
        {
            return OperationResult.Failure("Изберете обект от списъка.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        var user = AccountService.NewUser(manager);
        user.OrganizationId = organizationId;
        user.LocationId = locationId;
        user.IsApproved = true;
        // The administrator knows this password, so the manager must choose a new one.
        user.MustChangePassword = true;

        var result = await AccountService.CreateAsync(userManager, user, manager.Password, RoleSeed.Manager);
        if (result.Succeeded)
        {
            await transaction.CommitAsync();
        }

        return result;
    }

    public async Task<OperationResult> SetApprovedAsync(string actorId, string userId, bool isApproved)
    {
        var user = await (await StaffOfAsync(actorId)).FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            return OperationResult.Failure(NotFound);
        }

        user.IsApproved = isApproved;

        Counter? counter = null;
        if (!isApproved)
        {
            // A new stamp ends the open sessions; the counter is released like on "close".
            user.SecurityStamp = Guid.NewGuid().ToString();
            counter = await db.Counters.FirstOrDefaultAsync(c => c.CurrentEmployeeId == userId);
            if (counter != null)
            {
                await TicketMoves.ReleaseCounterAsync(db, counter, actorId, time.GetUtcNow().UtcDateTime);
            }
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure("Данните бяха променени междувременно. Опитайте отново.");
        }

        if (counter != null)
        {
            await notifier.QueueChangedAsync(counter.LocationId);
        }

        return OperationResult.Success();
    }

    public async Task<OperationResult> ResetPasswordAsync(string actorId, string userId, string temporaryPassword)
    {
        var user = await (await StaffOfAsync(actorId)).FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            return OperationResult.Failure(NotFound);
        }

        // Saved together with the new password by ResetPasswordAsync, which also ends the open sessions.
        user.MustChangePassword = true;
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var result = await userManager.ResetPasswordAsync(user, token, temporaryPassword);

        return result.Succeeded
            ? OperationResult.Success()
            : OperationResult.Failure(AccountService.Describe(result));
    }

    // The one place that decides whom the logged-in user may manage.
    private async Task<IQueryable<ApplicationUser>> StaffOfAsync(string actorId)
    {
        var organizationId = await db.OrganizationIdOfAsync(actorId);
        var locationId = await db.LocationIdOfAsync(actorId);

        if (organizationId != null && await db.UsersInRole(RoleSeed.Admin).AnyAsync(u => u.Id == actorId))
        {
            return db.UsersInRole(RoleSeed.Manager).Where(u => u.OrganizationId == organizationId);
        }

        if (locationId != null && await db.UsersInRole(RoleSeed.Manager).AnyAsync(u => u.Id == actorId))
        {
            return db.UsersInRole(RoleSeed.Employee).Where(u => u.LocationId == locationId);
        }

        return db.Users.Where(u => false);
    }

    private IQueryable<StaffRowDto> ToRows(IQueryable<ApplicationUser> users)
    {
        return users.Select(u => new StaffRowDto(
            u.Id,
            u.FullName,
            u.Email!,
            u.Location!.Name,
            db.Counters.Where(c => c.CurrentEmployeeId == u.Id).Select(c => c.Name).FirstOrDefault(),
            u.IsApproved));
    }
}
