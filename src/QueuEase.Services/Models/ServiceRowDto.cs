namespace QueuEase.Services.Models;

// HasTickets: the prefix is already printed on tickets, so it cannot be changed any more.
public record ServiceRowDto(
    int Id,
    string Name,
    string? NameEn,
    string Prefix,
    bool IsActive,
    int Waiting,
    IReadOnlyList<string> Counters,
    bool HasTickets);

public record ServiceInputDto(string Name, string? NameEn, string Prefix);
