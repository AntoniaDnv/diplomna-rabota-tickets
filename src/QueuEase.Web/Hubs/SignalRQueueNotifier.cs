using Microsoft.AspNetCore.SignalR;
using QueuEase.Services.Contracts;

namespace QueuEase.Web.Hubs;

// The services know only IQueueNotifier; this class sends the message through SignalR.
public class SignalRQueueNotifier : IQueueNotifier
{
    private readonly IHubContext<QueueHub> hub;

    public SignalRQueueNotifier(IHubContext<QueueHub> hub)
    {
        this.hub = hub;
    }

    public Task QueueChangedAsync(int locationId)
    {
        return hub.Clients.Group(QueueHub.GroupOf(locationId)).SendAsync(QueueHub.QueueChanged);
    }
}
