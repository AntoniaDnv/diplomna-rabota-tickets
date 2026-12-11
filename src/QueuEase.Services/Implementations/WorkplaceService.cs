using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;
using QueuEase.Services.State;

namespace QueuEase.Services.Implementations;

public class WorkplaceService : IWorkplaceService
{
    public const int MaxCallAttempts = 5;

    private readonly QueuEaseDbContext db;
    private readonly TimeProvider time;

    public WorkplaceService(QueuEaseDbContext db, TimeProvider time)
    {
        this.db = db;
        this.time = time;
    }

    public async Task<WorkplaceDto> GetStateAsync(string employeeId)
    {
        var employee = await db.Users
            .Where(u => u.Id == employeeId)
            .Select(u => new { u.FullName, u.LocationId })
            .FirstAsync();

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

            return new WorkplaceDto(employee.FullName, null, null, [], freeCounters, 0, 0);
        }

        var active = await ActiveTicketsOf(counter.Id)
            .Select(t => new { t.DisplayNumber, ServiceName = t.Service.Name, t.Service.Prefix, t.Status, t.QueuedAt, t.CalledAt })
            .FirstOrDefaultAsync();

        // How long the visitor waited: from joining the queue until being called.
        var activeTicket = active == null
            ? null
            : new ActiveTicketDto(
                active.DisplayNumber,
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

        return new WorkplaceDto(employee.FullName, counter.Name, activeTicket, queues, [], servedToday, noShowsToday);
    }

    public async Task<OperationResult> OpenCounterAsync(string employeeId, int counterId)
    {
        var locationId = await db.Users.Where(u => u.Id == employeeId).Select(u => u.LocationId).FirstOrDefaultAsync();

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

        var activeTicket = await ActiveTicketsOf(counter.Id).FirstOrDefaultAsync();
        if (activeTicket != null)
        {
            // Back to the queue with the same QueuedAt, so the next free counter calls it first (spec 7).
            TicketStateMachine.EnsureCanMove(activeTicket.Status, TicketStatus.Waiting);
            activeTicket.Status = TicketStatus.Waiting;
            activeTicket.CounterId = null;
            activeTicket.EmployeeId = null;
            AddEvent(activeTicket, TicketEventType.ReturnedToQueue, employeeId);
        }

        counter.CurrentEmployeeId = null;

        try
        {
            // The ticket and the counter are saved together or not at all.
            await db.SaveChangesAsync();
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
                .Select(c => new { c.Id, c.LocationId, ServiceIds = c.CounterServices.Select(cs => cs.ServiceId).ToList() })
                .FirstOrDefaultAsync();

            if (counter == null)
            {
                return OperationResult<string>.Failure("Първо отворете гише.");
            }

            if (await ActiveTicketsOf(counter.Id).AnyAsync())
            {
                return OperationResult<string>.Failure("Първо приключете текущия талон.");
            }

            // Arrival order (spec 4.3): the oldest waiting ticket of all services this counter serves.
            var ticket = await db.Tickets
                .Where(t => t.LocationId == counter.LocationId
                    && t.Status == TicketStatus.Waiting
                    && counter.ServiceIds.Contains(t.ServiceId))
                .OrderBy(t => t.QueuedAt)
                .ThenBy(t => t.Id)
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

    // Start, Complete and No-show differ only in the target status, the time column and the event.
    private async Task<OperationResult> MoveActiveTicketAsync(string employeeId, TicketStatus to, TicketEventType eventType)
    {
        var ticket = await db.Tickets.FirstOrDefaultAsync(t =>
            t.Counter!.CurrentEmployeeId == employeeId
            && (t.Status == TicketStatus.Called || t.Status == TicketStatus.InService));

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

        try
        {
            await db.SaveChangesAsync();
            return OperationResult.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure("Талонът беше променен междувременно. Опреснете страницата.");
        }
    }

    // Called or InService at this counter; the database allows at most one.
    private IQueryable<Ticket> ActiveTicketsOf(int counterId)
    {
        return db.Tickets.Where(t => t.CounterId == counterId
            && (t.Status == TicketStatus.Called || t.Status == TicketStatus.InService));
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
