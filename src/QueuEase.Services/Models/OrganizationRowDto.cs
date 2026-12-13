using QueuEase.Data.Enums;

namespace QueuEase.Services.Models;

public record OrganizationRowDto(
    int Id,
    string Name,
    OrganizationStatus Status,
    DateTime CreatedAtLocal,
    string? AdminName,
    string? AdminEmail,
    int Locations,
    int Users);
