using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

public interface ILocationService
{
    // The links of the location the user works at; null if the user has no location.
    Task<LocationLinksDto?> GetLinksForUserAsync(string userId);
}
