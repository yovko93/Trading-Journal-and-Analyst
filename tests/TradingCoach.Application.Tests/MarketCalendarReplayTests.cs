using System.Runtime.CompilerServices;
using FluentAssertions;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class TradingDayAndCalendarTests
{
    private readonly TradingDayResolver _resolver = new();

    [Fact]
    public void OvernightSessionUsesNextCmeTradingDate()
    {
        var value = _resolver.GetTradingDay(new DateTimeOffset(2026, 8, 23, 22, 30, 0, TimeSpan.Zero), "NQ");
        value.UtcDate.Should().Be(new DateOnly(2026, 8, 23));
        value.NewYorkDate.Should().Be(new DateOnly(2026, 8, 23));
        value.CmeTradingDate.Should().Be(new DateOnly(2026, 8, 24)); value.IsTradingDay.Should().BeTrue();
    }

    [Fact]
    public void UtcAndNewYorkDatesRemainDistinct() =>
        _resolver.GetTradingDay(new DateTimeOffset(2026, 8, 20, 1, 0, 0, TimeSpan.Zero), "ES")
            .NewYorkDate.Should().Be(new DateOnly(2026, 8, 19));

    [Fact]
    public void MaintenanceBreakIsNotTradingTime()
    {
        var value = _resolver.GetTradingDay(new DateTimeOffset(2026, 8, 20, 21, 30, 0, TimeSpan.Zero), "YM");
        value.IsMaintenanceBreak.Should().BeTrue(); value.IsTradingDay.Should().BeFalse();
    }

    [Fact] public void WeekendIsClosed() => new MarketCalendar().IsTradingDay(new DateOnly(2026, 8, 22), "NQ").Should().BeFalse();

    [Fact]
    public void ConfiguredHolidayOverridesWeekday()
    {
        var date = new DateOnly(2026, 8, 20);
        var calendar = new MarketCalendar([new("NQ", date, MarketCalendarOverrideType.Closed, null, null, "America/New_York")]);
        calendar.IsTradingDay(date, "NQ").Should().BeFalse(); calendar.GetSessions(date, "NQ").Should().BeEmpty();
    }

    [Fact]
    public void EarlyCloseOverrideShortensSession()
    {
        var date = new DateOnly(2026, 8, 20);
        var calendar = new MarketCalendar([new("ES", date, MarketCalendarOverrideType.EarlyClose, null, new TimeOnly(13, 0), "America/New_York")]);
        var session = calendar.GetSessions(date, "ES").Single();
        session.IsEarlyClose.Should().BeTrue(); session.ClosesAtUtc.Hour.Should().Be(17);
    }

    [Fact]
    public void DstTransitionSessionHasRealUtcDuration()
    {
        var session = new MarketCalendar().GetSessions(new DateOnly(2026, 11, 2), "NQ").Single();
        session.OpensAtUtc.Offset.Should().Be(TimeSpan.Zero); session.ClosesAtUtc.Should().BeAfter(session.OpensAtUtc);
    }
}

public sealed class MarketDataGapDetectorTests
{
    private readonly MarketDataGapDetector _detector = new();

    [Fact]
    public void DetectsOneAndMultipleMissingMinutes()
    {
        var from = new DateTimeOffset(2026, 8, 20, 13, 30, 0, TimeSpan.Zero);
        var present = Enumerable.Range(0, 10).Except([2, 5, 6]).Select(value => from.AddMinutes(value)).ToArray();
        var gaps = _detector.Detect(new(Guid.NewGuid(), "NQ", MarketTimeframe.OneMinute,
            from, from.AddMinutes(10), present, [])).ToArray();
        gaps.Should().HaveCount(2); gaps[0].ExpectedMissingBars.Should().Be(1); gaps[1].ExpectedMissingBars.Should().Be(2);
    }

    [Fact]
    public void MaintenanceBreakIsNotReportedAsGap()
    {
        var from = new DateTimeOffset(2026, 8, 20, 21, 0, 0, TimeSpan.Zero);
        _detector.Detect(new(Guid.NewGuid(), "ES", MarketTimeframe.OneMinute,
            from, from.AddHours(1), [], [])).Should().BeEmpty();
    }

    [Fact]
    public void WeekendAndHolidayAreNotReportedAsGaps()
    {
        var weekend = new DateTimeOffset(2026, 8, 22, 14, 0, 0, TimeSpan.Zero);
        _detector.Detect(new(Guid.NewGuid(), "YM", MarketTimeframe.OneMinute,
            weekend, weekend.AddHours(1), [], [])).Should().BeEmpty();
        var weekday = new DateTimeOffset(2026, 8, 20, 14, 0, 0, TimeSpan.Zero);
        _detector.Detect(new(Guid.NewGuid(), "YM", MarketTimeframe.OneMinute,
            weekday, weekday.AddHours(1), [], [new("YM", new DateOnly(2026, 8, 20),
                MarketCalendarOverrideType.Closed, null, null, "America/New_York")])).Should().BeEmpty();
    }
}

public sealed class MarketReplayServiceTests
{
    [Fact]
    public async Task ImmediateReplayIsChronologicalAndEmitsRollMarker()
    {
        var bars = new[]
        {
            Bar("NQU6", 0, false, null), Bar("NQZ6", 1, true, "NQU6"), Bar("NQZ6", 2, false, null),
        };
        var delay = new RecordingDelay(); var service = new MarketReplayService(new Query(bars.Reverse().ToArray()), delay);
        var events = await Read(service.ReplayAsync(new("NQ", bars[0].OpenTimeUtc,
            bars[^1].CloseTimeUtc, MarketTimeframe.OneMinute, FuturesRollRule.Volume,
            MarketReplaySpeed.Immediate), CancellationToken.None));
        events.Select(value => value.TimestampUtc).Should().BeInAscendingOrder();
        events.OfType<ContractRolledMarketDataEvent>().Should().ContainSingle();
        events.OfType<BarClosedMarketDataEvent>().Should().HaveCount(3);
        delay.Calls.Should().Be(0);
    }

    [Fact]
    public async Task TimedReplayUsesAbstractDelayAndPreservesContractIdentity()
    {
        var bars = new[] { Bar("ESU6", 0, false, null), Bar("ESU6", 1, false, null) };
        var delay = new RecordingDelay(); var service = new MarketReplayService(new Query(bars), delay);
        var events = await Read(service.ReplayAsync(new("ES", bars[0].OpenTimeUtc,
            bars[^1].CloseTimeUtc, MarketTimeframe.OneMinute, FuturesRollRule.Calendar,
            MarketReplaySpeed.TenX), CancellationToken.None));
        delay.Calls.Should().Be(1); events.OfType<BarClosedMarketDataEvent>().Should().OnlyContain(value => value.ContractSymbol == "ESU6");
    }

    [Fact]
    public async Task ReplayHonorsCancellation()
    {
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        var service = new MarketReplayService(new Query([Bar("YMU6", 0, false, null)]), new RecordingDelay());
        var action = async () => await Read(service.ReplayAsync(new("YM", DateTimeOffset.MinValue,
            DateTimeOffset.MaxValue, MarketTimeframe.OneMinute, FuturesRollRule.Calendar,
            MarketReplaySpeed.Immediate), cancellation.Token));
        await action.Should().ThrowAsync<OperationCanceledException>();
    }

    private static MarketBarDto Bar(string symbol, int minute, bool roll, string? previous)
    {
        var time = new DateTimeOffset(2026, 8, 20, 13, 30, 0, TimeSpan.Zero).AddMinutes(minute);
        return new(Guid.NewGuid(), symbol[..2], symbol, MarketTimeframe.OneMinute, time,
            time.AddMinutes(1), 100m, 101m, 99m, 100.25m, 10m,
            MarketDataQualityStatus.Valid, "provider-utc", roll, previous);
    }
    private static async Task<List<MarketDataEvent>> Read(IAsyncEnumerable<MarketDataEvent> values)
    { var result = new List<MarketDataEvent>(); await foreach (var value in values) result.Add(value); return result; }
    private sealed class Query(IReadOnlyList<MarketBarDto> values) : IMarketBarQueryService
    { public Task<IReadOnlyList<MarketBarDto>> GetBarsAsync(MarketBarQuery query, CancellationToken cancellationToken) => Task.FromResult(values); }
    private sealed class RecordingDelay : IReplayDelay
    { public int Calls { get; private set; } public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) { Calls++; return Task.CompletedTask; } }
}
