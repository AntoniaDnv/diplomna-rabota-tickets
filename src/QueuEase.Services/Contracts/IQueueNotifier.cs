namespace QueuEase.Services.Contracts;

// Tells the open screens of a location that something in its queues changed.
// The interface is here and the SignalR class is in Web, so the services do not depend on SignalR.
public interface IQueueNotifier
{
    Task QueueChangedAsync(int locationId);
}
