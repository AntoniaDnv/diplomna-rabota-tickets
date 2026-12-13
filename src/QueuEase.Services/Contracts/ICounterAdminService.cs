using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

// The counters of the manager's location.
public interface ICounterAdminService
{
    Task<IReadOnlyList<CounterRowDto>> GetAllAsync(string managerId);

    Task<CounterRowDto?> GetAsync(string managerId, int counterId);

    Task<OperationResult> CreateAsync(string managerId, CounterInputDto input);

    Task<OperationResult> UpdateAsync(string managerId, int counterId, CounterInputDto input);

    // Deactivating releases the counter first (spec 7).
    Task<OperationResult> SetActiveAsync(string managerId, int counterId, bool isActive);

    // For an employee who left without closing the counter.
    Task<OperationResult> ReleaseAsync(string managerId, int counterId);
}
