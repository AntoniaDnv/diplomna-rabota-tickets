using QueuEase.Data.Enums;
using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

// The platform owner's work (SuperAdmin).
public interface IOrganizationService
{
    Task<IReadOnlyList<OrganizationRowDto>> GetAllAsync(OrganizationStatus? status, string? search);

    // Approves a new organization (and its administrator) or starts a suspended one again.
    Task<OperationResult> ActivateAsync(int organizationId);

    // Rejects a new organization or stops an active one: nobody in it can log in, its kiosks and boards stop.
    Task<OperationResult> SuspendAsync(int organizationId);
}
