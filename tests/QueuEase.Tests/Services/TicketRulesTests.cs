using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Services.Common;
using QueuEase.Services.Implementations;
using QueuEase.Services.State;
using QueuEase.Services.Strategies;

namespace QueuEase.Tests.Services;

// The rules that do not need a database.
public class TicketRulesTests
{
    [Theory]
    [InlineData(TicketStatus.Waiting, TicketStatus.Called, true)]
    [InlineData(TicketStatus.Called, TicketStatus.InService, true)]
    [InlineData(TicketStatus.Called, TicketStatus.NoShow, true)]
    [InlineData(TicketStatus.Called, TicketStatus.Waiting, true)]
    [InlineData(TicketStatus.InService, TicketStatus.Completed, true)]
    [InlineData(TicketStatus.Waiting, TicketStatus.Completed, false)]
    [InlineData(TicketStatus.Called, TicketStatus.Completed, false)]
    [InlineData(TicketStatus.Completed, TicketStatus.Waiting, false)]
    [InlineData(TicketStatus.Expired, TicketStatus.Called, false)]
    public void StateMachine_AllowsOnlyTheMovesOfTheSpecification(TicketStatus from, TicketStatus to, bool expected)
    {
        Assert.Equal(expected, TicketStateMachine.CanMove(from, to));
    }

    [Theory]
    [InlineData("A", 7, "A007")]
    [InlineData("АБ", 42, "АБ042")]
    [InlineData("A", 1000, "A1000")]
    public void DisplayNumber_HasAtLeastThreeDigits(string prefix, int number, string expected)
    {
        Assert.Equal(expected, TicketService.FormatDisplayNumber(prefix, number));
    }

    // Service 1 has priority 2, service 2 has priority 1. The ticket of service 1 came first.
    private static readonly CounterService[] Links =
    [
        new() { ServiceId = 1, Priority = 2 },
        new() { ServiceId = 2, Priority = 1 },
    ];

    private static readonly Ticket[] Waiting =
    [
        new() { Id = 1, ServiceId = 1, QueuedAt = new DateTime(2026, 12, 10, 8, 0, 0) },
        new() { Id = 2, ServiceId = 2, QueuedAt = new DateTime(2026, 12, 10, 8, 5, 0) },
        new() { Id = 3, ServiceId = 2, QueuedAt = new DateTime(2026, 12, 10, 8, 3, 0) },
    ];

    [Fact]
    public void ArrivalOrder_CallsTheLongestWaitingFirst()
    {
        var order = new ArrivalOrderStrategy().Order(Waiting.AsQueryable(), Links.AsQueryable());
        Assert.Equal([1, 3, 2], order.Select(t => t.Id));
    }

    [Fact]
    public void ServicePriority_CallsTheMoreImportantServiceFirst()
    {
        var order = new ServicePriorityStrategy().Order(Waiting.AsQueryable(), Links.AsQueryable());
        Assert.Equal([3, 2, 1], order.Select(t => t.Id));
    }

    [Fact]
    public void SofiaDay_ChangesAtMidnightInSofia()
    {
        // Winter: UTC+2. 22:30 UTC on 31 December is already the next year in Sofia.
        Assert.Equal(new DateOnly(2027, 1, 1), SofiaTime.DateOf(new DateTime(2026, 12, 31, 22, 30, 0, DateTimeKind.Utc)));
        // Summer: UTC+3.
        Assert.Equal(new DateOnly(2026, 7, 2), SofiaTime.DateOf(new DateTime(2026, 7, 1, 21, 30, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateOnly(2026, 7, 1), SofiaTime.DateOf(new DateTime(2026, 7, 1, 20, 30, 0, DateTimeKind.Utc)));
    }

    [Theory]
    [InlineData("A", "А", true)]   // Latin and Cyrillic A
    [InlineData("BC", "ВС", true)]
    [InlineData("A", "Б", false)]
    public void Prefixes_ThatLookTheSame_AreFound(string first, string second, bool expected)
    {
        Assert.Equal(expected, PrefixRules.LookTheSame(first, second));
    }
}
