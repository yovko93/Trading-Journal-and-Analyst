using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class LiveReplayDeduplicator(IEnumerable<LiveReplayCursor> cursors)
{
    private sealed class State(LiveReplayCursor cursor)
    {
        public LiveReplayCursor Cursor { get; } = cursor;
        public int RecordsObservedAtCursorTimestamp { get; set; }
    }

    private readonly Dictionary<uint, State> _states = cursors.ToDictionary(
        value => value.ProviderInstrumentId, value => new State(value));

    public LiveReplayRecordDecision Evaluate(uint instrumentId, UnixNanoseconds timestamp)
    {
        if (!_states.TryGetValue(instrumentId, out var state)) return LiveReplayRecordDecision.Accept;
        if (timestamp < state.Cursor.LastTsEvent) return LiveReplayRecordDecision.OlderThanCursor;
        if (timestamp > state.Cursor.LastTsEvent) return LiveReplayRecordDecision.Accept;
        state.RecordsObservedAtCursorTimestamp++;
        return state.RecordsObservedAtCursorTimestamp <= state.Cursor.RecordsSeenAtLastTsEvent
            ? LiveReplayRecordDecision.Duplicate
            : LiveReplayRecordDecision.Accept;
    }
}

public sealed class LiveCandleBuilder(LiveMarketDataRuntimeSettings settings) : ILiveCandleBuilder
{
    private sealed class ContractState
    {
        public UnixNanoseconds MaximumEventTimestamp { get; set; }
        public SortedDictionary<DateTimeOffset, CandleBucket> Buckets { get; } = [];
    }

    private sealed class CandleBucket(LiveTradeEvent trade, DateTimeOffset openTime)
    {
        public string RootSymbol { get; } = trade.RootSymbol;
        public string ContractSymbol { get; } = trade.ContractSymbol;
        public uint InstrumentId { get; } = trade.InstrumentId;
        public DateTimeOffset OpenTimeUtc { get; } = openTime;
        public DateTimeOffset CloseTimeUtc { get; } = openTime.AddMinutes(1);
        public decimal Open { get; private set; } = trade.Price;
        public decimal High { get; private set; } = trade.Price;
        public decimal Low { get; private set; } = trade.Price;
        public decimal Close { get; private set; } = trade.Price;
        public decimal Volume { get; private set; } = trade.Size;
        public UnixNanoseconds FirstTimestamp { get; private set; } = trade.TsEvent;
        public UnixNanoseconds LastTimestamp { get; private set; } = trade.TsEvent;
        public uint FirstSequence { get; private set; } = trade.Sequence;
        public uint LastSequence { get; private set; } = trade.Sequence;
        public int TradeCount { get; private set; } = 1;
        public bool Finalized { get; set; }

        public void Add(LiveTradeEvent trade)
        {
            High = Math.Max(High, trade.Price);
            Low = Math.Min(Low, trade.Price);
            Volume += trade.Size;
            TradeCount++;
            if (trade.TsEvent < FirstTimestamp
                || trade.TsEvent == FirstTimestamp && trade.Sequence < FirstSequence)
            {
                FirstTimestamp = trade.TsEvent;
                FirstSequence = trade.Sequence;
                Open = trade.Price;
            }
            if (trade.TsEvent > LastTimestamp
                || trade.TsEvent == LastTimestamp && trade.Sequence >= LastSequence)
            {
                LastTimestamp = trade.TsEvent;
                LastSequence = trade.Sequence;
                Close = trade.Price;
            }
        }

        public LiveBuiltBar Build(bool correction) => new(RootSymbol, ContractSymbol, InstrumentId,
            OpenTimeUtc, CloseTimeUtc, Open, High, Low, Close, Volume,
            FirstTimestamp, LastTimestamp, LastSequence, TradeCount, correction);

        public LivePartialBar Partial() => new(RootSymbol, ContractSymbol, OpenTimeUtc,
            CloseTimeUtc, Open, High, Low, Close, Volume, TradeCount);
    }

    private readonly Dictionary<string, ContractState> _contracts = new(StringComparer.OrdinalIgnoreCase);
    private readonly long _allowedLateNanoseconds = checked(settings.AllowedLateTrade.Ticks * 100L);
    private readonly long _correctionNanoseconds = checked(settings.LateCorrectionWindow.Ticks * 100L);

    public LiveCandleProcessResult Process(LiveTradeEvent trade)
    {
        var product = CanonicalFuturesProductCatalog.Find(trade.RootSymbol);
        if (product is null) return new([], null, "LIVE_UNKNOWN_ROOT");
        if (trade.Price <= 0 || trade.Size <= 0) return new([], null, "LIVE_TRADE_VALUE_INVALID");
        if (trade.Price % product.TickSize != 0) return new([], null, "LIVE_PRICE_NOT_TICK_ALIGNED");

        if (!_contracts.TryGetValue(trade.ContractSymbol, out var state))
            _contracts[trade.ContractSymbol] = state = new();
        if (trade.TsEvent > state.MaximumEventTimestamp) state.MaximumEventTimestamp = trade.TsEvent;

        var eventTime = trade.TsEvent.ToDateTimeOffset();
        var open = new DateTimeOffset(eventTime.Year, eventTime.Month, eventTime.Day,
            eventTime.Hour, eventTime.Minute, 0, TimeSpan.Zero);
        if (!state.Buckets.TryGetValue(open, out var bucket))
        {
            var closeNs = UnixNanoseconds.FromDateTimeOffset(open.AddMinutes(1)).Value;
            if (state.MaximumEventTimestamp.Value - closeNs > _correctionNanoseconds)
                return new([], LatestPartial(state), "LIVE_TRADE_TOO_LATE", true);
            state.Buckets[open] = bucket = new(trade, open);
        }
        else
        {
            if (bucket.Finalized)
            {
                var closeNs = UnixNanoseconds.FromDateTimeOffset(bucket.CloseTimeUtc).Value;
                if (state.MaximumEventTimestamp.Value - closeNs > _correctionNanoseconds)
                    return new([], LatestPartial(state), "LIVE_TRADE_TOO_LATE", true);
                bucket.Add(trade);
                return new([bucket.Build(true)], LatestPartial(state));
            }
            bucket.Add(trade);
        }

        var finalized = FinalizeEligible(state, state.MaximumEventTimestamp);
        RemoveExpiredBuckets(state);
        return new(finalized, LatestPartial(state));
    }

    public IReadOnlyList<LiveBuiltBar> AdvanceWatermark(UnixNanoseconds eventWatermark)
    {
        var finalized = new List<LiveBuiltBar>();
        foreach (var state in _contracts.Values)
        {
            if (eventWatermark > state.MaximumEventTimestamp) state.MaximumEventTimestamp = eventWatermark;
            finalized.AddRange(FinalizeEligible(state, eventWatermark));
            RemoveExpiredBuckets(state);
        }
        return finalized.OrderBy(value => value.OpenTimeUtc)
            .ThenBy(value => value.ContractSymbol, StringComparer.Ordinal).ToArray();
    }

    public IReadOnlyList<LivePartialBar> GetPartialBars() => _contracts.Values
        .Select(LatestPartial).Where(value => value is not null).Cast<LivePartialBar>()
        .OrderBy(value => value.RootSymbol, StringComparer.Ordinal)
        .ThenBy(value => value.ContractSymbol, StringComparer.Ordinal).ToArray();

    public IReadOnlyList<LiveBuiltBar> HandleContractRoll(string rootSymbol,
        string oldContractSymbol, UnixNanoseconds eventWatermark)
    {
        if (!_contracts.TryGetValue(oldContractSymbol, out var state)) return [];
        if (!state.Buckets.Values.Any(value => value.RootSymbol.Equals(rootSymbol, StringComparison.OrdinalIgnoreCase))) return [];
        if (eventWatermark > state.MaximumEventTimestamp) state.MaximumEventTimestamp = eventWatermark;
        return FinalizeEligible(state, eventWatermark);
    }

    private List<LiveBuiltBar> FinalizeEligible(ContractState state, UnixNanoseconds watermark)
    {
        var finalized = new List<LiveBuiltBar>();
        foreach (var bucket in state.Buckets.Values)
        {
            if (bucket.Finalized) continue;
            var eligibleAt = checked(UnixNanoseconds.FromDateTimeOffset(bucket.CloseTimeUtc).Value
                + _allowedLateNanoseconds);
            if (watermark.Value < eligibleAt) continue;
            bucket.Finalized = true;
            finalized.Add(bucket.Build(false));
        }
        return finalized;
    }

    private void RemoveExpiredBuckets(ContractState state)
    {
        var threshold = state.MaximumEventTimestamp.Value - _correctionNanoseconds;
        foreach (var key in state.Buckets.Where(pair => pair.Value.Finalized
                     && UnixNanoseconds.FromDateTimeOffset(pair.Value.CloseTimeUtc).Value < threshold)
                     .Select(pair => pair.Key).ToArray())
            state.Buckets.Remove(key);
    }

    private static LivePartialBar? LatestPartial(ContractState state) => state.Buckets.Values
        .Where(value => !value.Finalized).OrderByDescending(value => value.OpenTimeUtc)
        .FirstOrDefault()?.Partial();
}

public sealed class LiveCrossMarketCoordinator(LiveMarketDataRuntimeSettings settings)
    : ILiveCrossMarketCoordinator
{
    private readonly Dictionary<uint, List<(LiveTradeEvent Trade, long Ordinal)>> _buffers = [];
    private readonly Dictionary<uint, UnixNanoseconds> _maximumTimestamps = [];
    private long _arrivalOrdinal;
    private readonly long _toleranceNanoseconds = checked(settings.OutOfOrderTolerance.Ticks * 100L);

    public int BufferedCount => _buffers.Values.Sum(value => value.Count);

    public IReadOnlyList<LiveTradeEvent> Add(LiveTradeEvent trade)
    {
        if (!_buffers.TryGetValue(trade.InstrumentId, out var buffer))
            _buffers[trade.InstrumentId] = buffer = [];
        buffer.Add((trade, ++_arrivalOrdinal));
        if (!_maximumTimestamps.TryGetValue(trade.InstrumentId, out var maximum)
            || trade.TsEvent > maximum) _maximumTimestamps[trade.InstrumentId] = trade.TsEvent;
        if (BufferedCount > settings.MaximumReorderRecords)
            throw new LiveMarketDataException("LIVE_REORDER_BUFFER_OVERFLOW",
                "The live reorder buffer reached its configured capacity.", true);
        return Drain(trade.InstrumentId, _maximumTimestamps[trade.InstrumentId].Value - _toleranceNanoseconds);
    }

    public IReadOnlyList<LiveTradeEvent> Flush()
    {
        var output = _buffers.Values.SelectMany(value => value)
            .OrderBy(value => value.Trade.TsEvent.Value)
            .ThenBy(value => value.Trade.Sequence)
            .ThenBy(value => value.Ordinal)
            .Select(value => value.Trade).ToArray();
        _buffers.Clear();
        _maximumTimestamps.Clear();
        return output;
    }

    private LiveTradeEvent[] Drain(uint instrumentId, long throughNanoseconds)
    {
        var buffer = _buffers[instrumentId];
        var ready = buffer.Where(value => value.Trade.TsEvent.Value <= throughNanoseconds)
            .OrderBy(value => value.Trade.TsEvent.Value)
            .ThenBy(value => value.Trade.Sequence)
            .ThenBy(value => value.Ordinal).ToArray();
        if (ready.Length == 0) return [];
        var ordinals = ready.Select(value => value.Ordinal).ToHashSet();
        buffer.RemoveAll(value => ordinals.Contains(value.Ordinal));
        return ready.Select(value => value.Trade).ToArray();
    }
}

public sealed class RollingLatencyMetrics
{
    private readonly Queue<decimal> _values;
    private readonly int _capacity;

    public RollingLatencyMetrics(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
        _values = new(capacity);
    }

    public bool TryAdd(decimal milliseconds)
    {
        if (milliseconds < 0) return false;
        _values.Enqueue(milliseconds);
        while (_values.Count > _capacity) _values.Dequeue();
        return true;
    }

    public LiveLatencyPercentiles Snapshot()
    {
        if (_values.Count == 0) return new(0, null, null, null, null);
        var ordered = _values.Order().ToArray();
        return new(ordered.Length, At(ordered, 0.50m), At(ordered, 0.95m),
            At(ordered, 0.99m), ordered[^1]);
    }

    private static decimal At(decimal[] ordered, decimal percentile)
    {
        var index = (int)Math.Ceiling(percentile * ordered.Length) - 1;
        return ordered[Math.Clamp(index, 0, ordered.Length - 1)];
    }
}

public sealed class LiveMarketFreshnessCalculator(
    ITradingDayResolver tradingDayResolver,
    IClock clock,
    LiveMarketDataRuntimeSettings settings)
{
    public LiveMarketFreshness Calculate(string rootSymbol, LiveConnectionState connectionState,
        DateTimeOffset? providerEvent, DateTimeOffset? providerReceive,
        DateTimeOffset? gatewaySend, DateTimeOffset? localReceive,
        DateTimeOffset? lastFinalizedBar)
    {
        var now = clock.UtcNow;
        var tradingDay = tradingDayResolver.GetTradingDay(now, rootSymbol);
        if (!tradingDay.IsTradingDay || tradingDay.IsMaintenanceBreak)
            return Result(LiveMarketFreshnessStatus.MarketClosed, false, "MARKET_EXPECTED_INACTIVE");
        if (connectionState == LiveConnectionState.Recovering)
            return Result(LiveMarketFreshnessStatus.Recovering, false, "REPLAY_RECOVERY_ACTIVE");
        if (connectionState != LiveConnectionState.Live)
            return Result(LiveMarketFreshnessStatus.Disconnected, false, "FEED_DISCONNECTED");
        if (providerEvent is null || localReceive is null)
            return Result(LiveMarketFreshnessStatus.Stale, false, "NO_LIVE_EVENT");

        var age = now - providerEvent.Value;
        if (age <= settings.FreshEventThreshold)
            return Result(LiveMarketFreshnessStatus.Live, true, "LIVE_EVENT_FRESH");
        if (age <= settings.CriticalEventThreshold)
            return Result(LiveMarketFreshnessStatus.Delayed, false, "LIVE_EVENT_DELAYED");
        return Result(LiveMarketFreshnessStatus.Stale, false, "FEED_STALE");

        LiveMarketFreshness Result(LiveMarketFreshnessStatus status, bool fresh, string reason) =>
            new(rootSymbol, providerEvent, providerReceive, gatewaySend, localReceive, lastFinalizedBar,
                Age(providerEvent), Age(providerReceive), Age(lastFinalizedBar), connectionState,
                status, fresh, reason);
        decimal? Age(DateTimeOffset? timestamp) => timestamp is null
            ? null : Math.Max(0m, (decimal)(now - timestamp.Value).TotalMilliseconds);
    }
}

public sealed class LiveRecoveryCoordinator(
    IMarketDataBackfillService backfill,
    LiveMarketDataRuntimeSettings settings) : ILiveRecoveryCoordinator
{
    public LiveMarketDataRecoveryDecision Decide(
        IReadOnlyCollection<LiveReplayCursor> cursors, DateTimeOffset now)
    {
        if (cursors.Count == 0) return new(LiveRecoveryMode.None, null, "NO_DURABLE_CURSOR");
        var earliest = cursors.MinBy(value => value.LastTsEvent.Value)!.LastTsEvent;
        var age = now.ToUniversalTime() - earliest.ToDateTimeOffset();
        if (settings.ReplayRecoveryEnabled && age >= TimeSpan.Zero && age <= settings.MaximumReplayAge)
            return new(LiveRecoveryMode.IntradayReplay, earliest, "RAW_INTRADAY_REPLAY_AVAILABLE");
        return new(LiveRecoveryMode.HistoricalBackfill, null, "CURSOR_OUTSIDE_INTRADAY_REPLAY_WINDOW");
    }

    public async Task RecoverHistoricallyAsync(IReadOnlyCollection<LiveReplayCursor> cursors,
        DateTimeOffset throughUtc, CancellationToken cancellationToken)
    {
        foreach (var cursor in cursors.GroupBy(value => value.RootSymbol,
                     StringComparer.OrdinalIgnoreCase).Select(value => value.MinBy(item => item.LastTsEvent.Value)!))
        {
            var from = cursor.LastTsEvent.ToDateTimeOffset();
            if (throughUtc <= from) continue;
            await backfill.BackfillAsync(new(cursor.RootSymbol, from, throughUtc,
                MarketTimeframe.OneMinute, FuturesContractSelection.VolumeFrontMonth, true),
                null, cancellationToken);
        }
    }
}

public sealed class LiveMarketDataException(
    string errorCode, string safeMessage, bool reconnectable, Exception? innerException = null)
    : Exception(safeMessage, innerException)
{
    public string ErrorCode { get; } = errorCode;
    public bool Reconnectable { get; } = reconnectable;
}
