using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

public interface ITicketService
{
    // null when the kiosk link is wrong or the location/organization is not active.
    Task<KioskDto?> GetKioskAsync(string kioskToken);

    // Issues the next daily number for the service (spec 9.1).
    Task<OperationResult<IssuedTicketDto>> IssueAsync(string kioskToken, int serviceId);

    // The same, pressed by an employee for a person who cannot use the kiosk.
    Task<OperationResult<IssuedTicketDto>> IssueByStaffAsync(string employeeId, int serviceId);

    // A ticket issued today by this kiosk; null for any other ticket.
    Task<IssuedTicketDto?> GetIssuedTicketAsync(string kioskToken, int ticketId);

    // A ticket issued today in the employee's location.
    Task<IssuedTicketDto?> GetIssuedTicketForStaffAsync(string employeeId, int ticketId);
}
