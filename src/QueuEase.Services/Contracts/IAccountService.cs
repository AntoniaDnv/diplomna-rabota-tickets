using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

// Self-registration (spec 5.3). New accounts cannot log in until somebody approves them.
public interface IAccountService
{
    // A Pending organization and its administrator.
    Task<OperationResult> RegisterOrganizationAsync(string organizationName, NewUserDto admin);

    // An employee of the location with this join code.
    Task<OperationResult> RegisterEmployeeAsync(string joinCode, NewUserDto employee);
}
