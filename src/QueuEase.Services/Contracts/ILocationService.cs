using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

// The manager's own location: links, keys and settings.
public interface ILocationService
{
    // The links of the location the user works at; null if the user has no location.
    Task<LocationLinksDto?> GetLinksForUserAsync(string userId);

    // Creates a new secret; the old link or code stops working at once (spec 5.4).
    Task<OperationResult> RegenerateAsync(string managerId, LocationKey key);

    Task<OperationResult> SaveSettingsAsync(string managerId, bool autoPrint, int ticketExpiryHours);

    // For live updates: which location a kiosk/board token or a staff member belongs to.
    Task<int?> FindIdByPublicTokenAsync(string token);

    Task<int?> FindIdByUserAsync(string userId);
}
