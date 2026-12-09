namespace QueuEase.Services.Models;

// The secret keys of a location, shown only to its manager.
public record LocationLinksDto(string LocationName, string KioskToken, string BoardToken, string JoinCode);
