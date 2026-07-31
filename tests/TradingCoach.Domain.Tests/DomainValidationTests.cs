using FluentAssertions;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Tests;

public sealed class DomainValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 31, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ExecutionRejectsZeroQuantity()
    {
        var act = () => CreateExecution(price: 20_000m, quantity: 0m, commission: 0m);

        act.Should().Throw<DomainValidationException>().WithMessage("*Quantity*greater than zero*");
    }

    [Fact]
    public void ExecutionRejectsZeroPrice()
    {
        var act = () => CreateExecution(price: 0m, quantity: 1m, commission: 0m);

        act.Should().Throw<DomainValidationException>().WithMessage("*Price*greater than zero*");
    }

    [Fact]
    public void ExecutionRejectsNegativeCommission()
    {
        var act = () => CreateExecution(price: 20_000m, quantity: 1m, commission: -0.01m);

        act.Should().Throw<DomainValidationException>().WithMessage("*Commission*negative*");
    }

    [Fact]
    public void JournalEntryRejectsInvalidConfidenceScore()
    {
        var act = () => CreateJournalEntry(confidenceScore: 11, disciplineScore: 5);

        act.Should().Throw<DomainValidationException>().WithMessage("*ConfidenceScore*1*10*");
    }

    [Fact]
    public void JournalEntryRejectsInvalidDisciplineScore()
    {
        var act = () => CreateJournalEntry(confidenceScore: 5, disciplineScore: 0);

        act.Should().Throw<DomainValidationException>().WithMessage("*DisciplineScore*1*10*");
    }

    [Fact]
    public void TradeRejectsCloseBeforeOpen()
    {
        var trade = CreateTrade();

        var act = () => trade.Close(Now.AddMinutes(-1), 0m, 0m, 0m, 0m, null, Now);

        act.Should().Throw<DomainValidationException>().WithMessage("*ClosedAt*OpenedAt*");
    }

    [Fact]
    public void WeeklyReviewRejectsEndBeforeStart()
    {
        var act = () => new WeeklyReview(
            Guid.NewGuid(),
            new DateOnly(2026, 8, 3),
            new DateOnly(2026, 8, 2),
            WeeklyReviewStatus.Pending,
            0,
            0m,
            Now);

        act.Should().Throw<DomainValidationException>().WithMessage("*WeekEndDate*WeekStartDate*");
    }

    [Fact]
    public void WeeklyReviewRejectsInvalidPerformanceScore()
    {
        var review = new WeeklyReview(
            Guid.NewGuid(),
            new DateOnly(2026, 7, 27),
            new DateOnly(2026, 8, 2),
            WeeklyReviewStatus.Pending,
            0,
            0m,
            Now);

        var act = () => review.SetPerformanceScore(101);

        act.Should().Throw<DomainValidationException>().WithMessage("*PerformanceScore*0*100*");
    }

    [Fact]
    public void TagRejectsEmptyName()
    {
        var act = () => new Tag(Guid.NewGuid(), "  ", null, Now);

        act.Should().Throw<DomainValidationException>().WithMessage("*Name*empty*");
    }

    [Fact]
    public void ScreenshotRejectsEmptyStoragePath()
    {
        var act = () => new TradeScreenshot(
            Guid.NewGuid(),
            ScreenshotType.Analysis,
            " ",
            null,
            null,
            null,
            null,
            Now);

        act.Should().Throw<DomainValidationException>().WithMessage("*StoragePath*empty*");
    }

    [Fact]
    public void TradeRejectsDirectionChangeAfterExecution()
    {
        var trade = CreateTrade();
        trade.AddExecution(CreateExecution(trade.Id, 20_000m, 1m, 0m), Now);

        var act = () => trade.ChangeDirection(TradeDirection.Short, Now);

        act.Should().Throw<DomainValidationException>().WithMessage("*direction*executions*");
    }

    private static Trade CreateTrade() =>
        new(
            Guid.NewGuid(),
            "NQ",
            "NQU26",
            TradeDirection.Long,
            Now,
            null,
            null,
            null,
            TradingSession.NewYorkAm,
            MarketBias.Bullish,
            true,
            null,
            null,
            Now);

    private static TradeExecution CreateExecution(decimal price, decimal quantity, decimal commission) =>
        CreateExecution(Guid.NewGuid(), price, quantity, commission);

    private static TradeExecution CreateExecution(
        Guid tradeId,
        decimal price,
        decimal quantity,
        decimal commission) =>
        new(
            tradeId,
            null,
            ExecutionSide.Buy,
            price,
            quantity,
            Now,
            commission,
            0m,
            ExecutionType.Entry,
            Now);

    private static TradeJournalEntry CreateJournalEntry(int? confidenceScore, int? disciplineScore) =>
        new(
            Guid.NewGuid(),
            JournalEntryType.PreTrade,
            TraderEmotion.Calm,
            confidenceScore,
            disciplineScore,
            "Plan is defined.",
            Now);
}
