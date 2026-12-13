using QueuEase.Data.Entities;
using QueuEase.Data.Enums;

namespace QueuEase.Services.Strategies;

// The oldest waiting ticket, whatever its service.
public class ArrivalOrderStrategy : ICallingStrategy
{
    public CallingMode Mode => CallingMode.ArrivalOrder;

    public IQueryable<Ticket> Order(IQueryable<Ticket> waiting, IQueryable<CounterService> links)
    {
        return waiting.OrderBy(t => t.QueuedAt).ThenBy(t => t.Id);
    }
}
