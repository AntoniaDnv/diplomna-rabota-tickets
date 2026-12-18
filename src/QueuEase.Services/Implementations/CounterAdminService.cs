using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;
using QueuEase.Services.State;

namespace QueuEase.Services.Implementations;

public class CounterAdminService : ICounterAdminService
{
    private const string NotFound = "Гишето не е намерено.";

    private readonly QueuEaseDbContext db;
    private readonly TimeProvider time;
    private readonly IQueueNotifier notifier;

    public CounterAdminService(QueuEaseDbContext db, TimeProvider time, IQueueNotifier notifier)
    {
        this.db = db;
        this.time = time;
        this.notifier = notifier;
    }

    public async Task<IReadOnlyList<CounterRowDto>> GetAllAsync(string managerId)
    {
        var locationId = await db.LocationIdOfAsync(managerId);
        return await ToRows(db.Counters.Where(c => c.LocationId == locationId)).ToListAsync();
    }

    public async Task<CounterRowDto?> GetAsync(string managerId, int counterId)
    {
        var locationId = await db.LocationIdOfAsync(managerId);
        return await ToRows(db.Counters.Where(c => c.Id == counterId && c.LocationId == locationId)).FirstOrDefaultAsync();
    }

    public async Task<OperationResult> CreateAsync(string managerId, CounterInputDto input)
    {
        if (await db.LocationIdOfAsync(managerId) is not int locationId)
        {
            return OperationResult.Failure("Обектът не е намерен.");
        }

        var counter = new Counter { LocationId = locationId };
        db.Counters.Add(counter);
        return await SaveAsync(counter, input);
    }

    public async Task<OperationResult> UpdateAsync(string managerId, int counterId, CounterInputDto input)
    {
        var counter = await FindAsync(managerId, counterId);
        return counter == null ? OperationResult.Failure(NotFound) : await SaveAsync(counter, input);
    }

    public async Task<OperationResult> SetActiveAsync(string managerId, int counterId, bool isActive)
    {
        var counter = await FindAsync(managerId, counterId);
        if (counter == null)
        {
            return OperationResult.Failure(NotFound);
        }

        counter.IsActive = isActive;
        return isActive ? await SaveStateAsync(counter) : await ReleaseAndSaveAsync(counter, managerId);
    }

    public async Task<OperationResult> ReleaseAsync(string managerId, int counterId)
    {
        var counter = await FindAsync(managerId, counterId);
        if (counter == null)
        {
            return OperationResult.Failure(NotFound);
        }

        return await ReleaseAndSaveAsync(counter, managerId);
    }

    private async Task<OperationResult> ReleaseAndSaveAsync(Counter counter, string managerId)
    {
        await TicketMoves.ReleaseCounterAsync(db, counter, managerId, time.GetUtcNow().UtcDateTime);
        return await SaveStateAsync(counter);
    }

    private async Task<OperationResult> SaveStateAsync(Counter counter)
    {
        try
        {
            await db.SaveChangesAsync();
            await notifier.QueueChangedAsync(counter.LocationId);
            return OperationResult.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure("Талонът на гишето беше променен междувременно. Опитайте отново.");
        }
    }

    private async Task<OperationResult> SaveAsync(Counter counter, CounterInputDto input)
    {
        // The service ids come from the browser: only services of this location are allowed.
        var ids = input.Services.Select(s => s.ServiceId).ToList();
        var found = await db.Services.CountAsync(s => s.LocationId == counter.LocationId && ids.Contains(s.Id));
        if (found != ids.Count || input.Services.Any(s => s.Priority < 1))
        {
            return OperationResult.Failure("Изберете услуги от списъка с приоритет 1 или по-голям.");
        }

        counter.Name = input.Name.Trim();
        counter.CallingMode = input.CallingMode;

        // Keep, change, add and remove links, so they match the form.
        foreach (var link in counter.CounterServices.ToList())
        {
            var chosen = input.Services.FirstOrDefault(s => s.ServiceId == link.ServiceId);
            if (chosen == null)
            {
                counter.CounterServices.Remove(link);
                db.CounterServices.Remove(link);
            }
            else
            {
                link.Priority = chosen.Priority;
            }
        }

        foreach (var chosen in input.Services.Where(s => counter.CounterServices.All(link => link.ServiceId != s.ServiceId)))
        {
            counter.CounterServices.Add(new CounterService
            {
                ServiceId = chosen.ServiceId,
                LocationId = counter.LocationId,
                Priority = chosen.Priority,
            });
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (SqlErrors.IsUniqueViolation(exception))
        {
            return OperationResult.Failure("Вече има гише с това име.");
        }

        await notifier.QueueChangedAsync(counter.LocationId);
        return OperationResult.Success();
    }

    private async Task<Counter?> FindAsync(string managerId, int counterId)
    {
        var locationId = await db.LocationIdOfAsync(managerId);
        return await db.Counters
            .Include(c => c.CounterServices)
            .FirstOrDefaultAsync(c => c.Id == counterId && c.LocationId == locationId);
    }

    internal static IQueryable<CounterRowDto> ToRows(IQueryable<Counter> counters)
    {
        return counters
            .OrderBy(c => c.Name)
            .Select(c => new CounterRowDto(
                c.Id,
                c.Name,
                c.CallingMode,
                c.IsActive,
                c.CurrentEmployee!.FullName,
                c.Tickets
                    .Where(t => t.Status == TicketStatus.Called || t.Status == TicketStatus.InService)
                    .Select(t => t.DisplayNumber)
                    .FirstOrDefault(),
                c.CounterServices
                    .OrderBy(cs => cs.Priority)
                    .Select(cs => new CounterServiceDto(cs.ServiceId, cs.Service.Name, cs.Service.Prefix, cs.Priority))
                    .ToList()));
    }
}
