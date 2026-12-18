using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Common;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;

namespace QueuEase.Services.Implementations;

public class LocationService : ILocationService
{
    private readonly QueuEaseDbContext db;

    public LocationService(QueuEaseDbContext db)
    {
        this.db = db;
    }

    public async Task<LocationLinksDto?> GetLinksForUserAsync(string userId)
    {
        // The location comes from the logged-in user, never from the URL,
        // so a manager can only see the keys of their own location.
        return await db.Users
            .Where(u => u.Id == userId && u.LocationId != null)
            .Select(u => new LocationLinksDto(
                u.Location!.Name,
                u.Location.KioskToken,
                u.Location.BoardToken,
                u.Location.JoinCode,
                u.Location.AutoPrint,
                u.Location.TicketExpiryHours))
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> RegenerateAsync(string managerId, LocationKey key)
    {
        var location = await FindAsync(managerId);
        if (location == null)
        {
            return OperationResult.Failure("Обектът не е намерен.");
        }

        switch (key)
        {
            case LocationKey.Kiosk:
                location.KioskToken = SecureCodes.NewToken();
                break;
            case LocationKey.Board:
                location.BoardToken = SecureCodes.NewToken();
                break;
            case LocationKey.JoinCode:
                location.JoinCode = SecureCodes.NewJoinCode();
                break;
            default:
                return OperationResult.Failure("Непознат ключ.");
        }

        await db.SaveChangesAsync();
        return OperationResult.Success();
    }

    public async Task<OperationResult> SaveSettingsAsync(string managerId, bool autoPrint, int ticketExpiryHours)
    {
        if (ticketExpiryHours < DataConstants.TicketExpiryHoursMin || ticketExpiryHours > DataConstants.TicketExpiryHoursMax)
        {
            return OperationResult.Failure(
                $"Срокът трябва да е от {DataConstants.TicketExpiryHoursMin} до {DataConstants.TicketExpiryHoursMax} часа.");
        }

        var location = await FindAsync(managerId);
        if (location == null)
        {
            return OperationResult.Failure("Обектът не е намерен.");
        }

        location.AutoPrint = autoPrint;
        location.TicketExpiryHours = ticketExpiryHours;
        await db.SaveChangesAsync();

        return OperationResult.Success();
    }

    public Task<int?> FindIdByPublicTokenAsync(string token)
    {
        return db.Locations
            .Where(l => (l.KioskToken == token || l.BoardToken == token)
                && l.IsActive
                && l.Organization.Status == OrganizationStatus.Active)
            .Select(l => (int?)l.Id)
            .FirstOrDefaultAsync();
    }

    public Task<int?> FindIdByUserAsync(string userId)
    {
        return db.LocationIdOfAsync(userId);
    }

    private async Task<Location?> FindAsync(string managerId)
    {
        var locationId = await db.LocationIdOfAsync(managerId);
        return await db.Locations.FirstOrDefaultAsync(l => l.Id == locationId);
    }
}
