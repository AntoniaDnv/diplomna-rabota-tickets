using QueuEase.Data.Enums;

namespace QueuEase.Services.Models;

public record CounterRowDto(
    int Id,
    string Name,
    CallingMode CallingMode,
    bool IsActive,
    string? EmployeeName,
    string? ActiveTicket,
    IReadOnlyList<CounterServiceDto> Services);

public record CounterServiceDto(int ServiceId, string ServiceName, string Prefix, int Priority);

public record CounterInputDto(string Name, CallingMode CallingMode, IReadOnlyList<CounterServiceInputDto> Services);

public record CounterServiceInputDto(int ServiceId, int Priority);
