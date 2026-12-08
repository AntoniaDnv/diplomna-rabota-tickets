using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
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
                u.Location.JoinCode))
            .FirstOrDefaultAsync();
    }
}
