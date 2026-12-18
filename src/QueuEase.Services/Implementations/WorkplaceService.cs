using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;
using QueuEase.Services.State;
using QueuEase.Services.Strategies;

namespace QueuEase.Services.Implementations;

public class WorkplaceService : IWorkplaceService
{
    public const int MaxCallAttempts = 5;

    private readonly QueuEaseDbContext db;
    private readonly TimeProvider time;
    private readonly ITicketExpiryService expiry;
    private readonly IQueueNotifier notifier;
    private readonly IEnumerable<ICallingStrategy> strategies;

    public WorkplaceService(
        QueuEaseDbContext db,
        TimeProvider time,
        ITicketExpiryService expiry,
        IQueueNotifier notifier,
        IEnumerable<ICallingStrategy> strategies)
    {
        this.db = db;
        this.time = time;
        this.expiry = expiry;
        this.notifier = notifier;
        this.strategies = strategies;
    }

    public async Task<WorkplaceDto> GetStateAsync(string employeeId)
    {
        var employee = await db.Users
            .Where(u => u.Id == employeeId)
            .Select(u => new { u.FullName, u.LocationId })
            .FirstAsync();

        if (employee.LocationId is int locationId)
        {
            // Example: yesterday's ticket nobody finished would block the counter this morning.
            await expiry.ExpireOldTicketsAsync(locationId);
        }

        var counter = await db.Counters
            .Where(c => c.CurrentEmployeeId == employeeId)
            .Select(c => new { c.Id, c.Name })
            .FirstOrDefaultAsync();

        if (counter == null)
        {
            var freeCounters = await db.Counters
                .Where(c => c.LocationId == employee.LocationId && c.IsActive && c.CurrentEmployeeId == null)
                .OrderBy(c => c.Name)
                .Select(c => new FreeCounterDto(c.Id, c.Name))
                .ToListAsync();

            return new WorkplaceDto(employee.FullName, null, null, [], freeCounters, [], 0, 0);
        }

        var active = await TicketMoves.ActiveTicketsOf(db, counter.Id)
            .Select(t => new { t.ServiceId, t.DisplayNumber, ServiceName = t.Service.Name, t.Service.Prefix, t.Status, t.QueuedAt, t.CalledAt })
            .FirstOrDefaultAsync();

        // How long the visitor waited: from joining the queue until being called.
        var activeTicket = active == null
            ? null
            : new ActiveTicketDto(
                active.DisplayNumber,
                active.ServiceId,
                active.ServiceName,
                active.Prefix,
                active.Status,
                (int)(active.CalledAt!.Value - active.QueuedAt).TotalMinutes);

        // Today's work at this counter, for the small statistics on the screen.
        var (todayStart, todayEnd) = SofiaTime.DayInUtc(SofiaTime.DateOf(time.GetUtcNow().UtcDateTime));
        var servedToday = await db.Tickets.CountAsync(t => t.CounterId == counter.Id
            && t.Status == TicketStatus.Completed
            && t.CompletedAt >= todayStart && t.CompletedAt < todayEnd);
        var noShowsToday = await db.Tickets.CountAsync(t => t.CounterId == counter.Id
            && t.Status == TicketStatus.NoShow
            && t.CalledAt >= todayStart && t.CalledAt < todayEnd);

        // How many people wait in each queue this counter serves.
        var queues = await db.CounterServices
            .Where(cs => cs.CounterId == counter.Id)
            .OrderBy(cs => cs.Priority)
            .Select(cs => new QueueCountDto(
                cs.Service.Name,
                cs.Service.Prefix,
                cs.Service.Tickets.Count(t => t.Status == TicketStatus.Waiting)))
            .ToListAsync();

        // For "redirect to" and "issue a ticket".
        var services = await db.Services
            .Where(s => s.LocationId == employee.LocationId && s.IsActive)
            .OrderBy(s => s.Id)
            .Select(s => new ServiceOptionDto(s.Id, s.Name, s.Prefix))
            .ToListAsync();

        return new WorkplaceDto(employee.FullName, counter.Name, activeTicket, queues, [], services, servedToday, noShowsToday);
    }

    public async Task<OperationResult> OpenCounterAsync(string employeeId, int counterId)
    {
        var locationId = await db.LocationIdOfAsync(employeeId);

        try
        {
            // One UPDATE that succeeds only if the counter is still free at this exact moment.
            // Two employees pressing "Open" together: the database lets only one of the UPDATEs change the row.
            var rows = await db.Counters
                .Where(c => c.Id == counterId
                    && c.LocationId == locationId
                    && c.IsActive
                    && c.CurrentEmployeeId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.CurrentEmployeeId, employeeId));

            return rows == 1
                ? OperationResult.Success()
                : OperationResult.Failure("Гишето вече е заето.");
        }
        catch (Exception exception) when (SqlErrors.IsUniqueViolation(exception))
        {
            // The unique index on Counters.CurrentEmployeeId: one employee, one counter.
            return OperationResult.Failure("Вече работите на друго гише.");
        }
    }

    public async Task<OperationResult> CloseCounterAsync(string employeeId)
    {
        var counter = await db.Counters.FirstOrDefaultAsync(c => c.CurrentEmployeeId == employeeId);
        if (counter == null)
        {
            return OperationResult.Failure("Нямате отворено гише.");
        }

        // The active ticket, if any, goes back to the queue with its place kept (spec 7).
        await TicketMoves.ReleaseCounterAsync(db, counter, employeeId, time.GetUtcNow().UtcDateTime);

        try
        {
            // The ticket and the counter are saved together or not at all.
            await db.SaveChangesAsync();
            await notifier.QueueChangedAsync(counter.LocationId);
            return OperationResult.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure("Талонът беше променен междувременно. Опитайте отново.");
        }
    }

    public async Task<OperationResult<string>> CallNextAsync(string employeeId)
    {
        for (var attempt = 1; attempt <= MaxCallAttempts; attempt++)
        {
            var counter = await db.Counters
                .Where(c => c.CurrentEmployeeId == employeeId)
                .Select(c => new { c.Id, c.LocationId, c.CallingMode, ServiceIds = c.CounterServices.Select(cs => cs.ServiceId).ToList() })
                .FirstOrDefaultAsync();

            if (counter == null)
            {
                return OperationResult<string>.Failure("Първо отворете гише.");
            }

            if (attempt == 1)
            {
                await expiry.ExpireOldTicketsAsync(counter.LocationId);
            }

            if (await TicketMoves.ActiveTicketsOf(db, counter.Id).AnyAsync())
            {
                return OperationResult<string>.Failure("Първо приключете текущия талон.");
            }

            var waiting = db.Tickets.Where(t => t.LocationId == counter.LocationId
                && t.Status == TicketStatus.Waiting
                && counter.ServiceIds.Contains(t.ServiceId));

            // The counter's calling mode decides who is first (Strategy pattern, spec 4.3).
            var strategy = strategies.Single(s => s.Mode == counter.CallingMode);
            var ticket = await strategy
                .Order(waiting, db.CounterServices.Where(cs => cs.CounterId == counter.Id))
                .FirstOrDefaultAsync();

            if (ticket == null)
            {
                return OperationResult<string>.Failure("Няма чакащи талони.");
            }

            TicketStateMachine.EnsureCanMove(ticket.Status, TicketStatus.Called);
            ticket.Status = TicketStatus.Called;
            ticket.CounterId = counter.Id;
            ticket.EmployeeId = employeeId;
            ticket.CalledAt = time.GetUtcNow().UtcDateTime;
            AddEvent(ticket, TicketEventType.Called, employeeId);

            try
            {
                await db.SaveChangesAsync();
                await notifier.QueueChangedAsync(counter.LocationId);
                return OperationResult<string>.Success(ticket.DisplayNumber);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another counter called the same ticket first (its RowVersion changed).
                // Forget it and take the next one (spec 9.2).
                db.ChangeTracker.Clear();
            }
            catch (DbUpdateException exception) when (SqlErrors.IsUniqueViolation(exception))
            {
                // The unique index "one active ticket per counter": a double click or a second browser tab.
                return OperationResult<string>.Failure("Гишето вече има активен талон.");
            }
        }

        return OperationResult<string>.Failure("Моля, опитайте отново.");
    }

    public Task<OperationResult> StartServiceAsync(string employeeId)
    {
        return MoveActiveTicketAsync(employeeId, TicketStatus.InService, TicketEventType.ServiceStarted);
    }

    public Task<OperationResult> CompleteAsync(string employeeId)
    {
        return MoveActiveTicketAsync(employeeId, TicketStatus.Completed, TicketEventType.Completed);
    }

    public Task<OperationResult> NoShowAsync(string employeeId)
    {
        return MoveActiveTicketAsync(employeeId, TicketStatus.NoShow, TicketEventType.NoShow);
    }

    public async Task<OperationResult> ReturnToQueueAsync(string employeeId)
    {
        var ticket = await FindActiveTicketAsync(employeeId);
        if (ticket == null)
        {
            return OperationResult.Failure("Нямате активен талон.");
        }

        TicketMoves.ReturnToQueue(ticket, employeeId, time.GetUtcNow().UtcDateTime);
        return await SaveTicketAsync(ticket);
    }

    public async Task<OperationResult> RedirectAsync(string employeeId, int serviceId, bool toEndOfQueue)
    {
        var ticket = await FindActiveTicketAsync(employeeId);
        if (ticket == null)
        {
            return OperationResult.Failure("Нямате активен талон.");
        }

        if (serviceId == ticket.ServiceId)
        {
            return OperationResult.Failure("Талонът вече е за тази услуга. Използвайте „Върни в опашката“.");
        }

        // Only an active service of the same location; the id comes from the browser.
        var isAllowed = await db.Services.AnyAsync(s =>
            s.Id == serviceId && s.LocationId == ticket.LocationId && s.IsActive);
        if (!isAllowed)
        {
            return OperationResult.Failure("Изберете активна услуга от списъка.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        ticket.Events.Add(new TicketEvent
        {
            Type = TicketEventType.Redirected,
            FromServiceId = ticket.ServiceId,
            ToServiceId = serviceId,
            EmployeeId = employeeId,
            OccurredAt = now,
        });

        // The number stays the same; only the queue changes (spec 4.1).
        TicketMoves.FreeFromCounter(ticket);
        ticket.ServiceId = serviceId;
        if (toEndOfQueue)
        {
            ticket.QueuedAt = now;
        }

        return await SaveTicketAsync(ticket);
    }

    // Start, Complete and No-show differ only in the target status, the time column and the event.
    private async Task<OperationResult> MoveActiveTicketAsync(string employeeId, TicketStatus to, TicketEventType eventType)
    {
        var ticket = await FindActiveTicketAsync(employeeId);
        if (ticket == null)
        {
            return OperationResult.Failure("Нямате активен талон.");
        }

        if (!TicketStateMachine.CanMove(ticket.Status, to))
        {
            return OperationResult.Failure("Това действие не е позволено в текущото състояние на талона.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (to == TicketStatus.InService)
        {
            ticket.ServiceStartedAt = now;
        }
        else if (to == TicketStatus.Completed)
        {
            ticket.CompletedAt = now;
        }

        ticket.Status = to;
        AddEvent(ticket, eventType, employeeId);
        return await SaveTicketAsync(ticket);
    }

    private Task<Ticket?> FindActiveTicketAsync(string employeeId)
    {
        return db.Tickets.FirstOrDefaultAsync(t =>
            t.Counter!.CurrentEmployeeId == employeeId
            && (t.Status == TicketStatus.Called || t.Status == TicketStatus.InService));
    }

    private async Task<OperationResult> SaveTicketAsync(Ticket ticket)
    {
        try
        {
            await db.SaveChangesAsync();
            await notifier.QueueChangedAsync(ticket.LocationId);
            return OperationResult.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure("Талонът беше променен междувременно. Опреснете страницата.");
        }
    }

    private void AddEvent(Ticket ticket, TicketEventType type, string employeeId)
    {
        ticket.Events.Add(new TicketEvent
        {
            Type = type,
            EmployeeId = employeeId,
            OccurredAt = time.GetUtcNow().UtcDateTime,
        });
    }
}
