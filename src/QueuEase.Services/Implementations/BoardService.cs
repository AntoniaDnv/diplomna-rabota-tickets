using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Enums;
using QueuEase.Services.Common;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;

namespace QueuEase.Services.Implementations;

public class BoardService : IBoardService
{
    // How many of the latest calls the screen shows.
    public const int RecentCallsShown = 6;

    private readonly QueuEaseDbContext db;
    private readonly TimeProvider time;

    public BoardService(QueuEaseDbContext db, TimeProvider time)
    {
        this.db = db;
        this.time = time;
    }

    public async Task<BoardDto?> GetBoardAsync(string boardToken)
    {
        var location = await db.Locations
            .Where(l => l.BoardToken == boardToken
                && l.IsActive
                && l.Organization.Status == OrganizationStatus.Active)
            .Select(l => new { l.Id, l.Name })
            .FirstOrDefaultAsync();

        if (location == null)
        {
            return null;
        }

        // CalledAt is stored in UTC, so "today" must be the Sofia day turned into a UTC range.
        var (todayStart, todayEnd) = SofiaTime.DayInUtc(SofiaTime.DateOf(time.GetUtcNow().UtcDateTime));

        // The latest calls first. A ticket returned to the queue has no counter, so it is not shown.
        var recentCalls = await db.Tickets
            .Where(t => t.LocationId == location.Id
                && t.CounterId != null
                && t.CalledAt >= todayStart
                && t.CalledAt < todayEnd)
            .OrderByDescending(t => t.CalledAt)
            .Take(RecentCallsShown)
            .Select(t => new BoardCallDto(t.DisplayNumber, t.Counter!.Name))
            .ToListAsync();

        var queues = await db.Services
            .Where(s => s.LocationId == location.Id && s.IsActive)
            .OrderBy(s => s.Id)
            .Select(s => new QueueCountDto(s.Name, s.Prefix, s.Tickets.Count(t => t.Status == TicketStatus.Waiting)))
            .ToListAsync();

        return new BoardDto(location.Name, recentCalls, queues);
    }
}
