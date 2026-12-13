namespace QueuEase.Services.Models;

public record LocationRowDto(
    int Id,
    string Name,
    string Address,
    bool IsActive,
    int ActiveServices,
    int ActiveCounters);
