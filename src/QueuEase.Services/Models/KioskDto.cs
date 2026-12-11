namespace QueuEase.Services.Models;

// What the kiosk screen needs: the location name and its active services.
public record KioskDto(string LocationName, IReadOnlyList<KioskServiceDto> Services);

// Waiting = how many people are already in this queue, shown on the service card.
public record KioskServiceDto(int Id, string Name, string Prefix, int Waiting);
