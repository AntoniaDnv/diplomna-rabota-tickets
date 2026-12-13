using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

// The people below the logged-in user: an administrator manages the managers of the organization,
// a manager manages the employees of the location. actorId decides who can be seen and changed.
public interface IStaffService
{
    Task<IReadOnlyList<StaffRowDto>> GetAllAsync(string actorId, string? search);

    Task<StaffRowDto?> GetAsync(string actorId, string userId);

    Task<OperationResult> CreateManagerAsync(string adminId, int locationId, NewUserDto manager);

    // true: the account may log in. false: it is logged out and its counter is released.
    Task<OperationResult> SetApprovedAsync(string actorId, string userId, bool isApproved);

    // A temporary password, changed by its owner at the next login.
    Task<OperationResult> ResetPasswordAsync(string actorId, string userId, string temporaryPassword);
}
