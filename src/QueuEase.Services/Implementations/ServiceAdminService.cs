using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;

namespace QueuEase.Services.Implementations;

public class ServiceAdminService : IServiceAdminService
{
    private const string NotFound = "Услугата не е намерена.";
    private const string PrefixTaken = "Вече има услуга с този или с еднакво изглеждащ префикс.";

    private readonly QueuEaseDbContext db;
    private readonly IQueueNotifier notifier;

    public ServiceAdminService(QueuEaseDbContext db, IQueueNotifier notifier)
    {
        this.db = db;
        this.notifier = notifier;
    }

    public async Task<IReadOnlyList<ServiceRowDto>> GetAllAsync(string managerId)
    {
        var locationId = await db.LocationIdOfAsync(managerId);
        return await ToRows(db.Services.Where(s => s.LocationId == locationId)).ToListAsync();
    }

    public async Task<ServiceRowDto?> GetAsync(string managerId, int serviceId)
    {
        var locationId = await db.LocationIdOfAsync(managerId);
        return await ToRows(db.Services.Where(s => s.Id == serviceId && s.LocationId == locationId)).FirstOrDefaultAsync();
    }

    public async Task<OperationResult> CreateAsync(string managerId, ServiceInputDto input)
    {
        if (await db.LocationIdOfAsync(managerId) is not int locationId)
        {
            return OperationResult.Failure("Обектът не е намерен.");
        }

        var service = new Service { LocationId = locationId };
        db.Services.Add(service);
        return await SaveAsync(service, input);
    }

    public async Task<OperationResult> UpdateAsync(string managerId, int serviceId, ServiceInputDto input)
    {
        var service = await FindAsync(managerId, serviceId);
        if (service == null)
        {
            return OperationResult.Failure(NotFound);
        }

        // A changed prefix could give the same number to two people on one day.
        if (service.Prefix != NormalizePrefix(input.Prefix)
            && await db.Tickets.AnyAsync(t => t.IssuedServiceId == serviceId))
        {
            return OperationResult.Failure("Префиксът не може да се променя, след като са издадени талони.");
        }

        return await SaveAsync(service, input);
    }

    public async Task<OperationResult> SetActiveAsync(string managerId, int serviceId, bool isActive)
    {
        var service = await FindAsync(managerId, serviceId);
        if (service == null)
        {
            return OperationResult.Failure(NotFound);
        }

        service.IsActive = isActive;
        await db.SaveChangesAsync();
        await notifier.QueueChangedAsync(service.LocationId);

        return OperationResult.Success();
    }

    private async Task<OperationResult> SaveAsync(Service service, ServiceInputDto input)
    {
        var prefix = NormalizePrefix(input.Prefix);
        if (!PrefixRules.IsValid(prefix))
        {
            return OperationResult.Failure("Префиксът е от 1 до 3 главни букви.");
        }

        var otherPrefixes = await db.Services
            .Where(s => s.LocationId == service.LocationId && s.Id != service.Id)
            .Select(s => s.Prefix)
            .ToListAsync();
        if (otherPrefixes.Any(other => PrefixRules.LookTheSame(other, prefix)))
        {
            return OperationResult.Failure(PrefixTaken);
        }

        service.Name = input.Name.Trim();
        service.NameEn = string.IsNullOrWhiteSpace(input.NameEn) ? null : input.NameEn.Trim();
        service.Prefix = prefix;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (SqlErrors.IsUniqueViolation(exception))
        {
            // Two managers saved the same prefix at the same moment.
            return OperationResult.Failure(PrefixTaken);
        }

        await notifier.QueueChangedAsync(service.LocationId);
        return OperationResult.Success();
    }

    private static string NormalizePrefix(string prefix)
    {
        return prefix.Trim().ToUpperInvariant();
    }

    private async Task<Service?> FindAsync(string managerId, int serviceId)
    {
        var locationId = await db.LocationIdOfAsync(managerId);
        return await db.Services.FirstOrDefaultAsync(s => s.Id == serviceId && s.LocationId == locationId);
    }

    private IQueryable<ServiceRowDto> ToRows(IQueryable<Service> services)
    {
        return services
            .OrderBy(s => s.Id)
            .Select(s => new ServiceRowDto(
                s.Id,
                s.Name,
                s.NameEn,
                s.Prefix,
                s.IsActive,
                s.Tickets.Count(t => t.Status == TicketStatus.Waiting),
                s.CounterServices.Where(cs => cs.Counter.IsActive).OrderBy(cs => cs.Counter.Name).Select(cs => cs.Counter.Name).ToList(),
                db.Tickets.Any(t => t.IssuedServiceId == s.Id)));
    }
}
