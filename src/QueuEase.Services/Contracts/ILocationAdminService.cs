using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

// The administrator's locations. adminId decides which organization is used.
public interface ILocationAdminService
{
    Task<IReadOnlyList<LocationRowDto>> GetAllAsync(string adminId);

    Task<LocationRowDto?> GetAsync(string adminId, int locationId);

    Task<OperationResult> CreateAsync(string adminId, string name, string address);

    Task<OperationResult> UpdateAsync(string adminId, int locationId, string name, string address);

    Task<OperationResult> SetActiveAsync(string adminId, int locationId, bool isActive);
}
