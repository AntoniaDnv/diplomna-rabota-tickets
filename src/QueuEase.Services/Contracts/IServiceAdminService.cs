using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

// The services (queues) of the manager's location.
public interface IServiceAdminService
{
    Task<IReadOnlyList<ServiceRowDto>> GetAllAsync(string managerId);

    Task<ServiceRowDto?> GetAsync(string managerId, int serviceId);

    Task<OperationResult> CreateAsync(string managerId, ServiceInputDto input);

    Task<OperationResult> UpdateAsync(string managerId, int serviceId, ServiceInputDto input);

    // An inactive service is not shown on the kiosk; the people already waiting are still served.
    Task<OperationResult> SetActiveAsync(string managerId, int serviceId, bool isActive);
}
