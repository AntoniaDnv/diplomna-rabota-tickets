namespace QueuEase.Services.Models;

public record NewUserDto(string FullName, string Email, string Password);

public record StaffRowDto(
    string Id,
    string FullName,
    string Email,
    string? LocationName,
    string? CounterName,
    bool IsApproved);
