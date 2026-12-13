using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

// The employee's work at a counter. Every method takes the logged-in employee's id;
// the counter and the ticket are found from it, never taken from the browser.
public interface IWorkplaceService
{
    Task<WorkplaceDto> GetStateAsync(string employeeId);

    Task<OperationResult> OpenCounterAsync(string employeeId, int counterId);

    // Returns an active ticket to the queue with its place kept (spec 7).
    Task<OperationResult> CloseCounterAsync(string employeeId);

    // Calls the next ticket according to the counter's calling mode; the value is its number.
    Task<OperationResult<string>> CallNextAsync(string employeeId);

    Task<OperationResult> StartServiceAsync(string employeeId);

    Task<OperationResult> CompleteAsync(string employeeId);

    Task<OperationResult> NoShowAsync(string employeeId);

    // The active ticket goes back to the same queue and keeps its place.
    Task<OperationResult> ReturnToQueueAsync(string employeeId);

    // The active ticket moves to another service of the location and keeps its number.
    // toEndOfQueue: false keeps the place; true puts it last (spec 4.2).
    Task<OperationResult> RedirectAsync(string employeeId, int serviceId, bool toEndOfQueue);
}
