using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Common;
using QueuEase.Data.Entities;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;
using QueuEase.Services.State;

namespace QueuEase.Services.Implementations;

public class LocationAdminService : ILocationAdminService
{
    private const string NotFound = "Обектът не е намерен.";

    private readonly QueuEaseDbContext db;
    private readonly TimeProvider time;

    public LocationAdminService(QueuEaseDbContext db, TimeProvider time)
    {
        this.db = db;
        this.time = time;
    }

    public async Task<IReadOnlyList<LocationRowDto>> GetAllAsync(string adminId)
    {
        var organizationId = await db.OrganizationIdOfAsync(adminId);
        return await ToRows(db.Locations.Where(l => l.OrganizationId == organizationId)).ToListAsync();
    }

    public async Task<LocationRowDto?> GetAsync(string adminId, int locationId)
    {
        var organizationId = await db.OrganizationIdOfAsync(adminId);
        return await ToRows(db.Locations.Where(l => l.Id == locationId && l.OrganizationId == organizationId))
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> CreateAsync(string adminId, string name, string address)
    {
        if (await db.OrganizationIdOfAsync(adminId) is not int organizationId)
        {
            return OperationResult.Failure("Нямате организация.");
        }

        db.Locations.Add(new Location
        {
            OrganizationId = organizationId,
            Name = name.Trim(),
            Address = address.Trim(),
            KioskToken = SecureCodes.NewToken(),
            BoardToken = SecureCodes.NewToken(),
            JoinCode = SecureCodes.NewJoinCode(),
        });
        await db.SaveChangesAsync();

        return OperationResult.Success();
    }

    public async Task<OperationResult> UpdateAsync(string adminId, int locationId, string name, string address)
    {
        var location = await FindAsync(adminId, locationId);
        if (location == null)
        {
            return OperationResult.Failure(NotFound);
        }

        location.Name = name.Trim();
        location.Address = address.Trim();
        await db.SaveChangesAsync();

        return OperationResult.Success();
    }

    public async Task<OperationResult> SetActiveAsync(string adminId, int locationId, bool isActive)
    {
        var location = await FindAsync(adminId, locationId);
        if (location == null)
        {
            return OperationResult.Failure(NotFound);
        }

        location.IsActive = isActive;

        if (!isActive)
        {
            // Nobody works in a closed location.
            var openCounters = await db.Counters
                .Where(c => c.LocationId == locationId && c.CurrentEmployeeId != null)
                .ToListAsync();
            foreach (var counter in openCounters)
            {
                await TicketMoves.ReleaseCounterAsync(db, counter, adminId, time.GetUtcNow().UtcDateTime);
            }
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure("Талон беше променен междувременно. Опитайте отново.");
        }

        if (!isActive)
        {
            await db.Users.Where(u => u.LocationId == locationId).SignOutEverywhereAsync();
        }

        return OperationResult.Success();
    }

    private async Task<Location?> FindAsync(string adminId, int locationId)
    {
        var organizationId = await db.OrganizationIdOfAsync(adminId);
        return await db.Locations.FirstOrDefaultAsync(l => l.Id == locationId && l.OrganizationId == organizationId);
    }

    private static IQueryable<LocationRowDto> ToRows(IQueryable<Location> locations)
    {
        return locations
            .OrderBy(l => l.Name)
            .Select(l => new LocationRowDto(
                l.Id,
                l.Name,
                l.Address,
                l.IsActive,
                l.Services.Count(s => s.IsActive),
                l.Counters.Count(c => c.IsActive)));
    }
}
