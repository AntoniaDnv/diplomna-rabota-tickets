namespace QueuEase.Services.Contracts;

public interface ITicketExpiryService
{
    // Marks unfinished tickets older than the location's limit as expired (spec 6.1).
    // Called at the start of issuing, calling and opening the workplace, not by a night job.
    Task ExpireOldTicketsAsync(int locationId);
}
