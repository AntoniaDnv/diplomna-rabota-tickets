using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Enums;
using QueuEase.Services.Contracts;
using QueuEase.Services.Models;

namespace QueuEase.Tests.Database;

// The path of a ticket through the queue, on a real SQL Server.
[Collection(DatabaseCollection.Name)]
public class QueueTests
{
    private readonly TestDatabase database;

    public QueueTests(TestDatabase database)
    {
        this.database = database;
        database.Clock.Now = TestClock.Start;
    }

    private async Task<string> IssueAsync(TestPlace place, int service)
    {
        // One minute between two visitors, so the order is clear.
        database.Clock.Now = database.Clock.Now.AddMinutes(1);
        var result = await database.RunAsync<ITicketService, OperationResult<IssuedTicketDto>>(
            s => s.IssueAsync(place.KioskToken, place.Services[service]));
        Assert.True(result.Succeeded, result.Error);
        return result.Value!.DisplayNumber;
    }

    private Task<TResult> WorkAsync<TResult>(Func<IWorkplaceService, Task<TResult>> action) => database.RunAsync(action);

    private async Task SucceedsAsync(Func<IWorkplaceService, Task<OperationResult>> action)
    {
        var result = await database.RunAsync(action);
        Assert.True(result.Succeeded, result.Error);
    }

    private Task<TicketStatus> StatusOfAsync(TestPlace place, string number) =>
        database.RunAsync<QueuEaseDbContext, TicketStatus>(db =>
            db.Tickets.Where(t => t.LocationId == place.LocationId && t.DisplayNumber == number).Select(t => t.Status).SingleAsync());

    [DatabaseFact]
    public async Task FiftyPeopleAtOnce_GetNumbersFrom1To50_WithoutGaps()
    {
        var place = await database.CreatePlaceAsync();

        var issued = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => Task.Run(async () =>
        {
            while (true)
            {
                var result = await database.RunAsync<ITicketService, OperationResult<IssuedTicketDto>>(
                    s => s.IssueAsync(place.KioskToken, place.Services[0]));
                if (result.Succeeded)
                {
                    return result.Value!.DisplayNumber;
                }
                // After 5 lost races the kiosk says "try again" and the visitor presses once more.
            }
        })));

        Assert.Equal(Enumerable.Range(1, 50).Select(n => $"A{n:D3}"), issued.Order());
    }

    [DatabaseFact]
    public async Task NumbersStartAgainFrom1_OnTheNextSofiaDay()
    {
        var place = await database.CreatePlaceAsync();

        Assert.Equal("A001", await IssueAsync(place, 0));
        Assert.Equal("A002", await IssueAsync(place, 0));
        Assert.Equal("B001", await IssueAsync(place, 1));

        database.Clock.Now = TestClock.Start.AddDays(1);
        Assert.Equal("A001", await IssueAsync(place, 0));
    }

    [DatabaseFact]
    public async Task TwoEmployees_NeverCallTheSameTicket()
    {
        var place = await database.CreatePlaceAsync();
        await IssueAsync(place, 0);
        await SucceedsAsync(w => w.OpenCounterAsync(place.EmployeeId, place.Counters[0]));
        await SucceedsAsync(w => w.OpenCounterAsync(place.SecondEmployeeId, place.Counters[1]));

        var results = await Task.WhenAll(
            Task.Run(() => WorkAsync(w => w.CallNextAsync(place.EmployeeId))),
            Task.Run(() => WorkAsync(w => w.CallNextAsync(place.SecondEmployeeId))));

        Assert.Single(results, r => r.Succeeded);
    }

    [DatabaseFact]
    public async Task OneCounter_HasOnlyOneEmployee()
    {
        var place = await database.CreatePlaceAsync();
        await SucceedsAsync(w => w.OpenCounterAsync(place.EmployeeId, place.Counters[0]));

        var second = await WorkAsync(w => w.OpenCounterAsync(place.SecondEmployeeId, place.Counters[0]));

        Assert.False(second.Succeeded);
    }

    [DatabaseFact]
    public async Task FromCallToCompletion()
    {
        var place = await database.CreatePlaceAsync();
        var number = await IssueAsync(place, 0);
        await SucceedsAsync(w => w.OpenCounterAsync(place.EmployeeId, place.Counters[0]));

        Assert.Equal(number, (await WorkAsync(w => w.CallNextAsync(place.EmployeeId))).Value);
        // Not started yet, so it cannot be completed.
        Assert.False((await WorkAsync(w => w.CompleteAsync(place.EmployeeId))).Succeeded);
        await SucceedsAsync(w => w.StartServiceAsync(place.EmployeeId));
        await SucceedsAsync(w => w.CompleteAsync(place.EmployeeId));

        Assert.Equal(TicketStatus.Completed, await StatusOfAsync(place, number));
    }

    [DatabaseFact]
    public async Task NoShow_EndsTheTicket()
    {
        var place = await database.CreatePlaceAsync();
        var number = await IssueAsync(place, 0);
        await SucceedsAsync(w => w.OpenCounterAsync(place.EmployeeId, place.Counters[0]));
        await WorkAsync(w => w.CallNextAsync(place.EmployeeId));

        await SucceedsAsync(w => w.NoShowAsync(place.EmployeeId));

        Assert.Equal(TicketStatus.NoShow, await StatusOfAsync(place, number));
        Assert.False((await WorkAsync(w => w.CallNextAsync(place.EmployeeId))).Succeeded);
    }

    // A001 is redirected to the walk-in queue, where B001 already waits.
    [DatabaseFact]
    public async Task Redirect_KeepsThePlaceOrGoesToTheEnd()
    {
        foreach (var toEnd in new[] { false, true })
        {
            var place = await database.CreatePlaceAsync();
            await IssueAsync(place, 0);
            await IssueAsync(place, 1);
            await SucceedsAsync(w => w.OpenCounterAsync(place.EmployeeId, place.Counters[0]));
            Assert.Equal("A001", (await WorkAsync(w => w.CallNextAsync(place.EmployeeId))).Value);

            database.Clock.Now = database.Clock.Now.AddMinutes(1);
            await SucceedsAsync(w => w.RedirectAsync(place.EmployeeId, place.Services[1], toEnd));

            var next = await WorkAsync(w => w.CallNextAsync(place.EmployeeId));
            Assert.Equal(toEnd ? "B001" : "A001", next.Value);
        }
    }

    [DatabaseFact]
    public async Task ClosingTheCounter_ReturnsTheActiveTicketToItsPlace()
    {
        var place = await database.CreatePlaceAsync();
        await IssueAsync(place, 0);
        await IssueAsync(place, 0);
        await SucceedsAsync(w => w.OpenCounterAsync(place.EmployeeId, place.Counters[0]));
        await WorkAsync(w => w.CallNextAsync(place.EmployeeId));

        await SucceedsAsync(w => w.CloseCounterAsync(place.EmployeeId));

        await SucceedsAsync(w => w.OpenCounterAsync(place.SecondEmployeeId, place.Counters[1]));
        Assert.Equal("A001", (await WorkAsync(w => w.CallNextAsync(place.SecondEmployeeId))).Value);
    }

    [DatabaseFact]
    public async Task Board_ShowsTheLatestCallFirst()
    {
        var place = await database.CreatePlaceAsync();
        await IssueAsync(place, 0);
        await IssueAsync(place, 0);
        await SucceedsAsync(w => w.OpenCounterAsync(place.EmployeeId, place.Counters[0]));
        await SucceedsAsync(w => w.OpenCounterAsync(place.SecondEmployeeId, place.Counters[1]));
        await WorkAsync(w => w.CallNextAsync(place.EmployeeId));
        database.Clock.Now = database.Clock.Now.AddMinutes(1);
        await WorkAsync(w => w.CallNextAsync(place.SecondEmployeeId));

        var links = await database.RunAsync<ILocationService, LocationLinksDto?>(l => l.GetLinksForUserAsync(place.ManagerId));
        var board = await database.RunAsync<IBoardService, BoardDto?>(b => b.GetBoardAsync(links!.BoardToken));

        Assert.Equal([new BoardCallDto("A002", "Гише 2"), new BoardCallDto("A001", "Гише 1")], board!.RecentCalls);
        // The kiosk link does not open the board.
        Assert.Null(await database.RunAsync<IBoardService, BoardDto?>(b => b.GetBoardAsync(place.KioskToken)));
    }

    // A ticket issued at 23:55 is still valid after midnight; it expires by age, not by date (spec 6.1).
    [DatabaseFact]
    public async Task Ticket_ExpiresAfter12Hours_NotAtMidnight()
    {
        var place = await database.CreatePlaceAsync();
        database.Clock.Now = new DateTimeOffset(2026, 12, 10, 21, 54, 0, TimeSpan.Zero);
        var number = await IssueAsync(place, 0);

        database.Clock.Now = database.Clock.Now.AddMinutes(10);
        await WorkAsync(w => w.GetStateAsync(place.EmployeeId));
        Assert.Equal(TicketStatus.Waiting, await StatusOfAsync(place, number));

        database.Clock.Now = database.Clock.Now.AddHours(12);
        await WorkAsync(w => w.GetStateAsync(place.EmployeeId));
        Assert.Equal(TicketStatus.Expired, await StatusOfAsync(place, number));
    }

    [DatabaseFact]
    public async Task StaffTicket_IsIssuedOnlyForTheOwnLocation()
    {
        var place = await database.CreatePlaceAsync();
        var other = await database.CreatePlaceAsync();

        var own = await database.RunAsync<ITicketService, OperationResult<IssuedTicketDto>>(
            s => s.IssueByStaffAsync(place.EmployeeId, place.Services[0]));
        var foreign = await database.RunAsync<ITicketService, OperationResult<IssuedTicketDto>>(
            s => s.IssueByStaffAsync(place.EmployeeId, other.Services[0]));

        Assert.True(own.Succeeded);
        Assert.False(foreign.Succeeded);
    }

    [DatabaseFact]
    public async Task Report_CountsTheTicketsOfTheOwnLocation()
    {
        var place = await database.CreatePlaceAsync();
        var other = await database.CreatePlaceAsync();
        await IssueAsync(place, 0);
        await IssueAsync(other, 0);
        await SucceedsAsync(w => w.OpenCounterAsync(place.EmployeeId, place.Counters[0]));
        database.Clock.Now = TestClock.Start.AddMinutes(11);
        await WorkAsync(w => w.CallNextAsync(place.EmployeeId));
        await SucceedsAsync(w => w.StartServiceAsync(place.EmployeeId));
        database.Clock.Now = TestClock.Start.AddMinutes(16);
        await SucceedsAsync(w => w.CompleteAsync(place.EmployeeId));

        var day = new DateOnly(2026, 12, 10);
        foreach (var userId in new[] { place.ManagerId, place.AdminId })
        {
            var report = await database.RunAsync<IReportService, ReportDto>(r => r.GetReportAsync(userId, new ReportFilter(day, day)));
            Assert.Equal(new ReportSummaryDto(1, 1, 0, 0, 10, 5), report.Summary);
        }

        var overview = await database.RunAsync<IReportService, OverviewDto?>(r => r.GetOverviewAsync(place.ManagerId));
        Assert.Equal(1, overview!.OpenCounters);
    }
}
