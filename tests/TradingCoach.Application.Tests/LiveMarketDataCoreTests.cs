using FluentAssertions;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class LiveReplayDeduplicatorTests
{
    [Fact]
    public void ReplaySkipsPersistedOrdinalAndAcceptsNewRecordsAtSameNanosecond()
    {
        var timestamp = new UnixNanoseconds(123_456_789);
        var dedupe = new LiveReplayDeduplicator([new("NQ", 42, timestamp, 3, 100)]);

        dedupe.Evaluate(42, new(timestamp.Value - 1)).Should().Be(LiveReplayRecordDecision.OlderThanCursor);
        dedupe.Evaluate(42, timestamp).Should().Be(LiveReplayRecordDecision.Duplicate);
        dedupe.Evaluate(42, timestamp).Should().Be(LiveReplayRecordDecision.Duplicate);
        dedupe.Evaluate(42, timestamp).Should().Be(LiveReplayRecordDecision.Duplicate);
        dedupe.Evaluate(42, timestamp).Should().Be(LiveReplayRecordDecision.Accept);
        dedupe.Evaluate(42, new(timestamp.Value + 1)).Should().Be(LiveReplayRecordDecision.Accept);
    }

    [Fact]
    public void CursorsAreIndependentPerInstrument()
    {
        var dedupe = new LiveReplayDeduplicator([
            new("NQ", 1, new(100), 1, 10), new("ES", 2, new(200), 2, 20),
        ]);
        dedupe.Evaluate(1, new(100)).Should().Be(LiveReplayRecordDecision.Duplicate);
        dedupe.Evaluate(2, new(200)).Should().Be(LiveReplayRecordDecision.Duplicate);
        dedupe.Evaluate(1, new(100)).Should().Be(LiveReplayRecordDecision.Accept);
        dedupe.Evaluate(2, new(200)).Should().Be(LiveReplayRecordDecision.Duplicate);
    }

    [Fact]
    public void RecoveryReplayFromNinetyFiveThroughOneHundredTenAcceptsOnlyNewSuffix()
    {
        var dedupe = new LiveReplayDeduplicator([new("NQ", 1, new(100), 1, 100)]);

        var decisions = Enumerable.Range(95, 16)
            .Select(value => dedupe.Evaluate(1, new(value))).ToArray();

        decisions.Take(6).Should().OnlyContain(value => value != LiveReplayRecordDecision.Accept);
        decisions.Skip(6).Should().OnlyContain(value => value == LiveReplayRecordDecision.Accept);
    }
}

public sealed class LiveCandleBuilderTests
{
    private static readonly DateTimeOffset Start = new(2026, 8, 27, 13, 30, 0, TimeSpan.Zero);

    [Fact]
    public void BuildsTradeBasedOneMinuteOhlcvAndFinalizesOnEventWatermark()
    {
        var builder = Builder();
        builder.Process(Trade(Start.AddSeconds(1), 25_000m, 2m, 1));
        builder.Process(Trade(Start.AddSeconds(40), 25_001m, 3m, 2));
        var result = builder.Process(Trade(Start.AddMinutes(1), 25_000.50m, 1m, 3));

        result.Finalized.Should().ContainSingle().Which.Should().Match<LiveBuiltBar>(value =>
            value.Open == 25_000m && value.High == 25_001m && value.Low == 25_000m
            && value.Close == 25_001m && value.Volume == 5m && value.TradeCount == 2
            && value.LastTradeSequence == 2 && !value.IsCorrection);
    }

    [Fact]
    public void DoesNotSynthesizeEmptyMinutes()
    {
        var builder = Builder();
        builder.Process(Trade(Start, 25_000m, 1m, 1));
        var result = builder.Process(Trade(Start.AddMinutes(5), 25_001m, 1m, 2));
        result.Finalized.Should().ContainSingle(value => value.OpenTimeUtc == Start);
        builder.GetPartialBars().Should().ContainSingle(value => value.OpenTimeUtc == Start.AddMinutes(5));
    }

    [Fact]
    public void RevisesFinalizedCandleInsideCorrectionWindow()
    {
        var builder = Builder(correction: TimeSpan.FromMinutes(5));
        builder.Process(Trade(Start, 25_000m, 1m, 1));
        builder.Process(Trade(Start.AddMinutes(1), 25_001m, 1m, 2));

        var correction = builder.Process(Trade(Start.AddSeconds(30), 25_002m, 4m, 3));

        correction.Finalized.Should().ContainSingle().Which.Should().Match<LiveBuiltBar>(value =>
            value.IsCorrection && value.High == 25_002m && value.Close == 25_002m && value.Volume == 5m);
    }

    [Fact]
    public void VeryLateTradeRequestsHistoricalReconciliation()
    {
        var builder = Builder(correction: TimeSpan.FromMinutes(2));
        builder.Process(Trade(Start, 25_000m, 1m, 1));
        builder.Process(Trade(Start.AddMinutes(5), 25_001m, 1m, 2));

        var result = builder.Process(Trade(Start.AddSeconds(20), 25_002m, 1m, 3));

        result.RejectionCode.Should().Be("LIVE_TRADE_TOO_LATE");
        result.RequiresHistoricalReconciliation.Should().BeTrue();
    }

    [Fact]
    public void ContractsNeverShareCandleState()
    {
        var builder = Builder();
        builder.Process(Trade(Start, 25_000m, 1m, 1, "NQU6", 1));
        builder.Process(Trade(Start, 25_100m, 1m, 1, "NQZ6", 2));
        var values = builder.AdvanceWatermark(UnixNanoseconds.FromDateTimeOffset(Start.AddMinutes(1)));
        values.Should().HaveCount(2);
        values.Single(value => value.ContractSymbol == "NQU6").Open.Should().Be(25_000m);
        values.Single(value => value.ContractSymbol == "NQZ6").Open.Should().Be(25_100m);
    }

    [Fact]
    public void TickMisalignmentIsRejectedWithoutRounding()
    {
        Builder().Process(Trade(Start, 25_000.13m, 1m, 1)).RejectionCode
            .Should().Be("LIVE_PRICE_NOT_TICK_ALIGNED");
    }

    private static LiveCandleBuilder Builder(TimeSpan? correction = null) => new(new()
    { AllowedLateTrade = TimeSpan.Zero, LateCorrectionWindow = correction ?? TimeSpan.FromMinutes(5) });

    private static LiveTradeEvent Trade(DateTimeOffset at, decimal price, decimal size, uint sequence,
        string contract = "NQU6", uint instrument = 1) => new()
    {
        Provider = "Databento", RootSymbol = "NQ", ContractSymbol = contract,
        InstrumentId = instrument, PublisherId = 1,
        TsEvent = UnixNanoseconds.FromDateTimeOffset(at),
        TsRecv = UnixNanoseconds.FromDateTimeOffset(at.AddTicks(10)),
        LocalReceivedAt = at.AddTicks(20), Price = price, Size = size,
        Sequence = sequence, AggressorSide = LiveAggressorSide.Buy,
    };
}

public sealed class LiveCrossMarketCoordinatorTests
{
    [Fact]
    public void ReordersPerInstrumentByNanosecondsSequenceAndArrival()
    {
        var coordinator = new LiveCrossMarketCoordinator(new()
        { OutOfOrderTolerance = TimeSpan.FromTicks(1), MaximumReorderRecords = 100 });
        coordinator.Add(Trade(300, 3)).Should().BeEmpty();
        coordinator.Add(Trade(100, 1)).Should().ContainSingle(value => value.Sequence == 1);
        coordinator.Add(Trade(200, 2)).Should().ContainSingle(value => value.Sequence == 2);
        coordinator.Flush().Should().ContainSingle(value => value.Sequence == 3);
    }

    private static LiveTradeEvent Trade(long nanoseconds, uint sequence) => new()
    {
        Provider = "Databento", RootSymbol = "NQ", ContractSymbol = "NQU6",
        InstrumentId = 1, PublisherId = 1, TsEvent = new(nanoseconds), TsRecv = new(nanoseconds),
        LocalReceivedAt = DateTimeOffset.UnixEpoch, Price = 25_000m, Size = 1m,
        Sequence = sequence, AggressorSide = LiveAggressorSide.None,
    };
}

public sealed class LiveTimestampAndFreshnessTests
{
    [Theory]
    [InlineData(0L)]
    [InlineData(1_772_000_000_123_456_700L)]
    [InlineData(-1L)]
    public void UnixNanosecondsPreserveIdentityAtHundredNanosecondDateTimeResolution(long value)
    {
        var timestamp = new UnixNanoseconds(value);
        var roundTrip = UnixNanoseconds.FromDateTimeOffset(timestamp.ToDateTimeOffset());
        var lostNanoseconds = (value % 100 + 100) % 100;
        roundTrip.Value.Should().Be(value - lostNanoseconds);
    }

    [Fact]
    public void FreshnessUsesProviderEventAgeAndSessionAwareness()
    {
        var clock = new FakeClock(new(2026, 8, 27, 14, 0, 0, TimeSpan.Zero));
        var calculator = new LiveMarketFreshnessCalculator(new TradingDayResolver(), clock,
            new() { FreshEventThreshold = TimeSpan.FromSeconds(2), WarningEventThreshold = TimeSpan.FromSeconds(5) });
        calculator.Calculate("NQ", LiveConnectionState.Live, clock.UtcNow.AddSeconds(-1),
            clock.UtcNow, clock.UtcNow, clock.UtcNow, clock.UtcNow.AddMinutes(-1)).Status
            .Should().Be(LiveMarketFreshnessStatus.Live);
        calculator.Calculate("NQ", LiveConnectionState.Live, clock.UtcNow.AddSeconds(-3),
            clock.UtcNow, clock.UtcNow, clock.UtcNow, clock.UtcNow.AddMinutes(-1)).Status
            .Should().Be(LiveMarketFreshnessStatus.Delayed);
        calculator.Calculate("NQ", LiveConnectionState.Live, clock.UtcNow.AddSeconds(-16),
            clock.UtcNow, clock.UtcNow, clock.UtcNow, clock.UtcNow.AddMinutes(-1)).Status
            .Should().Be(LiveMarketFreshnessStatus.Stale);
        calculator.Calculate("NQ", LiveConnectionState.Recovering, clock.UtcNow,
            clock.UtcNow, clock.UtcNow, clock.UtcNow, null).Status
            .Should().Be(LiveMarketFreshnessStatus.Recovering);
    }

    private sealed class FakeClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow { get; } = now; }
}

public sealed class LiveRecoveryCoordinatorTests
{
    [Fact]
    public async Task AgedOutCursorUsesHistoricalBridgeForEachRoot()
    {
        var now = new DateTimeOffset(2026, 8, 27, 14, 0, 0, TimeSpan.Zero);
        var backfill = new RecordingBackfill();
        var coordinator = new LiveRecoveryCoordinator(backfill,
            new() { ReplayRecoveryEnabled = true, MaximumReplayAge = TimeSpan.FromHours(24) });
        LiveReplayCursor[] cursors = [
            new("NQ", 1, UnixNanoseconds.FromDateTimeOffset(now.AddHours(-25)), 1, 1),
            new("ES", 2, UnixNanoseconds.FromDateTimeOffset(now.AddHours(-26)), 1, 1),
            new("YM", 3, UnixNanoseconds.FromDateTimeOffset(now.AddHours(-27)), 1, 1),
        ];

        coordinator.Decide(cursors, now).Mode.Should().Be(LiveRecoveryMode.HistoricalBackfill);
        await coordinator.RecoverHistoricallyAsync(cursors, now, default);

        backfill.Requests.Select(value => value.RootSymbol).Should().Equal("NQ", "ES", "YM");
        backfill.Requests.Should().OnlyContain(value => value.Timeframe == MarketTimeframe.OneMinute
            && value.ForceRefresh && value.To == now);
    }

    private sealed class RecordingBackfill : IMarketDataBackfillService
    {
        public List<MarketDataBackfillRequest> Requests { get; } = [];
        public Task<MarketDataBackfillResult> BackfillAsync(MarketDataBackfillRequest request,
            Guid? requestedByUserId, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new MarketDataBackfillResult(Guid.NewGuid(), 0, 0, 0, 0, 0, 0, false));
        }

        public Task<MarketDataGapRepairResult> RepairGapAsync(Guid gapId, Guid? requestedByUserId,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
