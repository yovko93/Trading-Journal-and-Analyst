using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public readonly record struct UnixNanoseconds(long Value) : IComparable<UnixNanoseconds>
{
    public static UnixNanoseconds FromDateTimeOffset(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();
        var seconds = utc.ToUnixTimeSeconds();
        var remainderTicks = utc.UtcTicks - DateTimeOffset.FromUnixTimeSeconds(seconds).UtcTicks;
        return new(checked(seconds * 1_000_000_000L + remainderTicks * 100L));
    }

    public DateTimeOffset ToDateTimeOffset()
    {
        var seconds = Math.DivRem(Value, 1_000_000_000L, out var nanoseconds);
        if (nanoseconds < 0) { seconds--; nanoseconds += 1_000_000_000L; }
        return DateTimeOffset.FromUnixTimeSeconds(seconds).AddTicks(nanoseconds / 100L);
    }

    public int CompareTo(UnixNanoseconds other) => Value.CompareTo(other.Value);
    public static bool operator <(UnixNanoseconds left, UnixNanoseconds right) => left.Value < right.Value;
    public static bool operator >(UnixNanoseconds left, UnixNanoseconds right) => left.Value > right.Value;
    public static bool operator <=(UnixNanoseconds left, UnixNanoseconds right) => left.Value <= right.Value;
    public static bool operator >=(UnixNanoseconds left, UnixNanoseconds right) => left.Value >= right.Value;
}

public sealed record LiveMarketSubscription(
    IReadOnlyList<string> RootSymbols,
    string Dataset = "GLBX.MDP3",
    string Schema = "trades",
    string InputSymbology = "parent",
    UnixNanoseconds? Start = null,
    bool TsOutEnabled = true);

public sealed record LiveTradeEvent
{
    public required string Provider { get; init; }
    public required string RootSymbol { get; init; }
    public required string ContractSymbol { get; init; }
    public required uint InstrumentId { get; init; }
    public required ushort PublisherId { get; init; }
    public required UnixNanoseconds TsEvent { get; init; }
    public required UnixNanoseconds TsRecv { get; init; }
    public UnixNanoseconds? TsOut { get; init; }
    public required DateTimeOffset LocalReceivedAt { get; init; }
    public required decimal Price { get; init; }
    public required decimal Size { get; init; }
    public required uint Sequence { get; init; }
    public required LiveAggressorSide AggressorSide { get; init; }
}

public enum LiveGatewaySystemCode
{
    Heartbeat = 0,
    SubscriptionAcknowledged = 1,
    SlowReaderWarning = 2,
    ReplayCompleted = 3,
    EndOfInterval = 4,
    Unknown = 255,
}

public enum LiveGatewayErrorCode
{
    AuthenticationFailed = 1,
    ApiKeyDeactivated = 2,
    ConnectionLimitExceeded = 3,
    SymbolResolutionFailed = 4,
    InvalidSubscription = 5,
    InternalError = 6,
    SkippedRecordsAfterSlowReading = 7,
    ReplayDataAgedOut = 8,
    Unknown = 255,
}

public abstract record LiveGatewayEvent(
    UnixNanoseconds TsEvent, DateTimeOffset LocalReceivedAt, UnixNanoseconds? TsOut);

public sealed record LiveGatewayTradeEvent(
    ushort PublisherId,
    uint InstrumentId,
    UnixNanoseconds EventTimestamp,
    UnixNanoseconds TsRecv,
    UnixNanoseconds? GatewayTimestamp,
    DateTimeOffset ReceivedAt,
    decimal Price,
    decimal Size,
    uint Sequence,
    LiveAggressorSide AggressorSide)
    : LiveGatewayEvent(EventTimestamp, ReceivedAt, GatewayTimestamp);

public sealed record LiveGatewaySymbolMappingEvent(
    uint InstrumentId,
    UnixNanoseconds EventTimestamp,
    DateTimeOffset ReceivedAt,
    string InputSymbol,
    string RawSymbol,
    UnixNanoseconds Start,
    UnixNanoseconds End)
    : LiveGatewayEvent(EventTimestamp, ReceivedAt, null);

public sealed record LiveGatewaySystemEvent(
    UnixNanoseconds EventTimestamp,
    DateTimeOffset ReceivedAt,
    UnixNanoseconds? GatewayTimestamp,
    LiveGatewaySystemCode Code,
    string SafeMessage)
    : LiveGatewayEvent(EventTimestamp, ReceivedAt, GatewayTimestamp);

public sealed record LiveGatewayErrorEvent(
    UnixNanoseconds EventTimestamp,
    DateTimeOffset ReceivedAt,
    UnixNanoseconds? GatewayTimestamp,
    LiveGatewayErrorCode Code,
    bool IsLast,
    bool IsPermanent,
    string SafeMessage)
    : LiveGatewayEvent(EventTimestamp, ReceivedAt, GatewayTimestamp);

public sealed record LiveGatewayConnectionInfo(
    string ProviderSessionId,
    byte DbnVersion,
    string Dataset,
    bool IsRecovery);

public sealed record LiveReplayCursor(
    string RootSymbol,
    uint ProviderInstrumentId,
    UnixNanoseconds LastTsEvent,
    int RecordsSeenAtLastTsEvent,
    uint? LastSequence);

public enum LiveReplayRecordDecision
{
    Accept,
    Duplicate,
    OlderThanCursor,
}

public sealed record LiveBuiltBar(
    string RootSymbol,
    string ContractSymbol,
    uint ProviderInstrumentId,
    DateTimeOffset OpenTimeUtc,
    DateTimeOffset CloseTimeUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal Volume,
    UnixNanoseconds FirstTradeTsEvent,
    UnixNanoseconds LastTradeTsEvent,
    uint LastTradeSequence,
    int TradeCount,
    bool IsCorrection);

public sealed record LivePartialBar(
    string RootSymbol,
    string ContractSymbol,
    DateTimeOffset OpenTimeUtc,
    DateTimeOffset CloseTimeUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal Volume,
    int TradeCount);

public sealed record LiveCandleProcessResult(
    IReadOnlyList<LiveBuiltBar> Finalized,
    LivePartialBar? Partial,
    string? RejectionCode = null,
    bool RequiresHistoricalReconciliation = false);

public sealed record LiveMarketFreshness(
    string RootSymbol,
    DateTimeOffset? LastProviderEventUtc,
    DateTimeOffset? LastProviderReceiveUtc,
    DateTimeOffset? LastGatewaySendUtc,
    DateTimeOffset? LastLocalReceiveUtc,
    DateTimeOffset? LastFinalizedBarUtc,
    decimal? EventAgeMs,
    decimal? ReceiveAgeMs,
    decimal? BarAgeMs,
    LiveConnectionState ConnectionState,
    LiveMarketFreshnessStatus Status,
    bool IsFresh,
    string FreshnessReason);

public sealed record LiveLatencyPercentiles(
    int Count, decimal? P50Ms, decimal? P95Ms, decimal? P99Ms, decimal? MaximumMs);

public sealed record LiveInstrumentStatus(
    string RootSymbol,
    string? ContractSymbol,
    uint? ProviderInstrumentId,
    LiveMarketFreshness Freshness,
    DateTimeOffset? LastFinalizedBarUtc,
    UnixNanoseconds? CursorTimestamp,
    int CursorRecordsAtTimestamp,
    uint? LastSequence,
    LiveLatencyPercentiles EventToLocal,
    LiveLatencyPercentiles GatewayToLocal,
    bool IsSmtReady,
    IReadOnlyList<string> Warnings);

public sealed record LiveThroughputStatus(
    decimal RecordsPerSecond,
    decimal AcceptedPerSecond,
    decimal DuplicatesPerSecond,
    decimal RejectedPerSecond,
    decimal CandleFinalizationsPerSecond,
    int ChannelDepth,
    decimal? IctProcessingDurationMs);

public sealed record LiveConnectionSessionModel(
    Guid Id,
    string? ProviderSessionId,
    LiveConnectionState State,
    DateTimeOffset StartedAt,
    DateTimeOffset? AuthenticatedAt,
    DateTimeOffset? LiveAt,
    DateTimeOffset? LastRecordReceivedAt,
    DateTimeOffset? LastHeartbeatReceivedAt,
    DateTimeOffset? EndedAt,
    int ReconnectCount,
    int RecoveryCount,
    long RecordsReceived,
    long RecordsAccepted,
    long RecordsDeduplicated,
    long RecordsRejected,
    string? ErrorCode,
    string? SafeFailureReason);

public sealed record LiveMarketDataStatusModel(
    bool Enabled,
    string Provider,
    string Dataset,
    string? LeaderInstanceId,
    LiveConnectionState ConnectionState,
    LiveRecoveryMode RecoveryMode,
    LiveConnectionSessionModel? Session,
    IReadOnlyList<LiveInstrumentStatus> Instruments,
    LiveThroughputStatus Throughput,
    int UnresolvedGapCount,
    decimal? ProviderCostEstimate,
    IReadOnlyList<LiveConnectionSessionModel> RecentSessions);

public sealed record LiveIctInstrumentContext(
    string RootSymbol,
    DateTimeOffset? LatestFinalizedBarUtc,
    string? ContractSymbol,
    IReadOnlyList<IctDetectedFeature> Features,
    IReadOnlyList<IctDetectedScenario> Scenarios,
    LiveMarketFreshness Freshness,
    IReadOnlyList<string> Warnings);

public sealed record LiveIctContextModel(
    DateTimeOffset AsOfUtc,
    IReadOnlyList<LiveIctInstrumentContext> Instruments,
    bool IsSmtReady,
    IReadOnlyList<IctDetectedFeature> CrossMarketSmt,
    IReadOnlyList<string> Warnings);

public sealed record LiveIctScenarioQuery(
    string? Symbol, IctScenarioState? State, int? MinimumScore);

public sealed record LiveMarketDataRecoveryDecision(
    LiveRecoveryMode Mode, UnixNanoseconds? ReplayStart, string Reason);

public sealed class LiveMarketDataRuntimeSettings
{
    public bool Enabled { get; init; }
    public string Provider { get; init; } = "Databento";
    public string Dataset { get; init; } = "GLBX.MDP3";
    public string Schema { get; init; } = "trades";
    public IReadOnlyList<string> ParentSymbols { get; init; } = ["NQ.FUT", "ES.FUT", "YM.FUT"];
    public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromSeconds(10);
    public int HeartbeatTimeoutMultiplier { get; init; } = 3;
    public TimeSpan ConnectionTimeout { get; init; } = TimeSpan.FromSeconds(15);
    public TimeSpan AuthenticationTimeout { get; init; } = TimeSpan.FromSeconds(15);
    public bool ReconnectEnabled { get; init; } = true;
    public TimeSpan InitialReconnectDelay { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan MaximumReconnectDelay { get; init; } = TimeSpan.FromSeconds(30);
    public int MaximumConsecutiveReconnectAttempts { get; init; } = 20;
    public bool ReplayRecoveryEnabled { get; init; } = true;
    public TimeSpan MaximumReplayAge { get; init; } = TimeSpan.FromHours(24);
    public bool TsOutEnabled { get; init; } = true;
    public TimeSpan CursorFlushInterval { get; init; } = TimeSpan.FromSeconds(1);
    public int CursorFlushRecordCount { get; init; } = 1_000;
    public TimeSpan AllowedLateTrade { get; init; } = TimeSpan.FromMilliseconds(1_000);
    public TimeSpan LateCorrectionWindow { get; init; } = TimeSpan.FromMinutes(5);
    public TimeSpan OutOfOrderTolerance { get; init; } = TimeSpan.FromMilliseconds(250);
    public int MaximumReorderRecords { get; init; } = 10_000;
    public int ChannelCapacity { get; init; } = 16_384;
    public int MaximumRecordBytes { get; init; } = 4_096;
    public int MaximumUnknownInstrumentRecords { get; init; } = 1_000;
    public TimeSpan UnknownInstrumentTimeout { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan FreshEventThreshold { get; init; } = TimeSpan.FromSeconds(2);
    public TimeSpan WarningEventThreshold { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan CriticalEventThreshold { get; init; } = TimeSpan.FromSeconds(15);
    public TimeSpan LeaseDuration { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan LeaseHeartbeatInterval { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan StandbyPollInterval { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan DiagnosticFlushInterval { get; init; } = TimeSpan.FromSeconds(5);
    public int LatencyWindowSize { get; init; } = 2_048;
    public int IncrementalIctLookbackBars { get; init; } = 10_000;
}
