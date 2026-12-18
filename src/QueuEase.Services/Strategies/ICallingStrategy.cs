using QueuEase.Data.Entities;
using QueuEase.Data.Enums;

namespace QueuEase.Services.Strategies;

// Strategy pattern (spec 4.3): each class knows one way to order the waiting tickets of a counter.
// A new calling mode = a new class; WorkplaceService does not change.
public interface ICallingStrategy
{
    CallingMode Mode { get; }

    // waiting: the tickets this counter may call. links: the services the counter serves, with priorities.
    IQueryable<Ticket> Order(IQueryable<Ticket> waiting, IQueryable<CounterService> links);
}
