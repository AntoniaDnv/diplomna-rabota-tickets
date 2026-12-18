namespace QueuEase.Services.Models;

// The secret keys and the settings of a location, shown only to its manager.
public record LocationLinksDto(
    string LocationName,
    string KioskToken,
    string BoardToken,
    string JoinCode,
    bool AutoPrint,
    int TicketExpiryHours);

public enum LocationKey
{
    Kiosk,
    Board,
    JoinCode
}
