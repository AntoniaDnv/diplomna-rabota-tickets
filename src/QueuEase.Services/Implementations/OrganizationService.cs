using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Enums;
using QueuEase.Data.Seeding;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;

namespace QueuEase.Services.Implementations;

public class OrganizationService : IOrganizationService
{
    private readonly QueuEaseDbContext db;

    public OrganizationService(QueuEaseDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyList<OrganizationRowDto>> GetAllAsync(OrganizationStatus? status, string? search)
    {
        var organizations = db.Organizations.AsQueryable();

        if (status != null)
        {
            organizations = organizations.Where(o => o.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            organizations = organizations.Where(o => o.Name.Contains(search.Trim()));
        }

        var admins = db.UsersInRole(RoleSeed.Admin);

        // Pending first (0), because they wait for a decision.
        return await organizations
            .OrderBy(o => o.Status)
            .ThenBy(o => o.Name)
            .Select(o => new OrganizationRowDto(
                o.Id,
                o.Name,
                o.Status,
                SofiaTime.ToLocal(o.CreatedAt),
                admins.Where(a => a.OrganizationId == o.Id).OrderBy(a => a.Id).Select(a => a.FullName).FirstOrDefault(),
                admins.Where(a => a.OrganizationId == o.Id).OrderBy(a => a.Id).Select(a => a.Email).FirstOrDefault(),
                o.Locations.Count,
                o.Users.Count))
            .ToListAsync();
    }

    public async Task<OperationResult> ActivateAsync(int organizationId)
    {
        var organization = await db.Organizations.FindAsync(organizationId);
        if (organization == null)
        {
            return OperationResult.Failure("Организацията не е намерена.");
        }

        organization.Status = OrganizationStatus.Active;

        // Approving the organization also approves the administrator who registered it.
        var admins = await db.UsersInRole(RoleSeed.Admin)
            .Where(u => u.OrganizationId == organizationId)
            .ToListAsync();
        foreach (var admin in admins)
        {
            admin.IsApproved = true;
        }

        await db.SaveChangesAsync();
        return OperationResult.Success();
    }

    public async Task<OperationResult> SuspendAsync(int organizationId)
    {
        var organization = await db.Organizations.FindAsync(organizationId);
        if (organization == null)
        {
            return OperationResult.Failure("Организацията не е намерена.");
        }

        // New logins are refused by ApprovedUserConfirmation; the people already inside are logged out.
        organization.Status = OrganizationStatus.Suspended;
        await db.SaveChangesAsync();
        await db.Users.Where(u => u.OrganizationId == organizationId).SignOutEverywhereAsync();

        return OperationResult.Success();
    }
}
