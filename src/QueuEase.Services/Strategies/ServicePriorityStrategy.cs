using QueuEase.Data.Entities;
using QueuEase.Data.Enums;

namespace QueuEase.Services.Strategies;

// First the service with the highest priority (1 is the highest), then the oldest ticket in it.
public class ServicePriorityStrategy : ICallingStrategy
{
    public CallingMode Mode => CallingMode.ServicePriority;

    public IQueryable<Ticket> Order(IQueryable<Ticket> waiting, IQueryable<CounterService> links)
    {
        return waiting
            .OrderBy(t => links.Where(l => l.ServiceId == t.ServiceId).Min(l => l.Priority))
            .ThenBy(t => t.QueuedAt)
            .ThenBy(t => t.Id);
    }
}
