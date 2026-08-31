using TradingCoach.Contracts.Ict;

namespace TradingCoach.Contracts.MarketData;

public sealed record LiveLatencyResponse(decimal? P50Ms, decimal? P95Ms, decimal? P99Ms);
public sealed record LiveFreshnessResponse(string Status, bool IsFresh, string Reason,
    DateTimeOffset? LastProviderEventUtc, DateTimeOffset? LastProviderReceiveUtc,
    DateTimeOffset? LastGatewaySendUtc, DateTimeOffset? LastLocalReceiveUtc,
    DateTimeOffset? LastFinalizedBarUtc, decimal? EventAgeMs, decimal? ReceiveAgeMs,
    decimal? BarAgeMs);
public sealed record LiveInstrumentStatusResponse(string RootSymbol, string? ContractSymbol,
    uint? ProviderInstrumentId, LiveFreshnessResponse Freshness, long? CursorTimestampNanoseconds,
    int CursorRecordsAtTimestamp, uint? LastSequence, LiveLatencyResponse EventToLocal,
    LiveLatencyResponse GatewayToLocal, bool IsSmtReady, IReadOnlyList<string> Warnings);
public sealed record LiveSessionResponse(Guid Id, string? ProviderSessionId, string State,
    DateTimeOffset StartedAt, DateTimeOffset? AuthenticatedAt, DateTimeOffset? LiveAt,
    DateTimeOffset? LastRecordReceivedAt, DateTimeOffset? LastHeartbeatReceivedAt,
    DateTimeOffset? EndedAt, int ReconnectCount, int RecoveryCount, long RecordsReceived,
    long RecordsAccepted, long RecordsDeduplicated, long RecordsRejected,
    string? ErrorCode, string? SafeFailureReason);
public sealed record LiveThroughputResponse(decimal RecordsPerSecond, decimal AcceptedPerSecond,
    decimal DuplicatesPerSecond, decimal RejectedPerSecond,
    decimal CandleFinalizationsPerSecond, int ChannelDepth, decimal? IctProcessingDurationMs);
public sealed record LiveMarketDataStatusResponse(bool Enabled, string Provider, string Dataset,
    string? LeaderInstanceId, string ConnectionState, string RecoveryMode,
    LiveSessionResponse? Session, IReadOnlyList<LiveInstrumentStatusResponse> Instruments,
    LiveThroughputResponse Throughput, int UnresolvedGapCount, decimal? ProviderCostEstimate,
    IReadOnlyList<LiveSessionResponse> RecentSessions);
public sealed record LivePartialBarResponse(string RootSymbol, string ContractSymbol,
    DateTimeOffset OpenTimeUtc, DateTimeOffset CloseTimeUtc, decimal Open, decimal High,
    decimal Low, decimal Close, decimal Volume, int TradeCount);

public sealed record LiveIctFeatureResponse(string Key, string RootSymbol, string ContractSymbol,
    IctFeatureType FeatureType, MarketTimeframe Timeframe, IctDirection Direction,
    DateTimeOffset DetectedAtUtc, DateTimeOffset? ConfirmedAtUtc,
    DateTimeOffset? InvalidatedAtUtc, decimal? Price, decimal? PriceLow,
    decimal? PriceHigh, IctFeatureState State, decimal? Strength,
    string AlgorithmCode, string AlgorithmVersion);
public sealed record LiveIctScenarioFactorResponse(string RuleCode, int Weight, bool Satisfied,
    IReadOnlyList<string> EvidenceFeatureKeys);
public sealed record LiveIctScenarioObjectiveResponse(decimal Price, string FeatureKey);
public sealed record LiveIctScenarioResponse(string Key, string RootSymbol,
    DateTimeOffset EvaluatedAtUtc, IctScenarioType Type, IctDirection Direction, int Score,
    decimal? EntryZoneLow, decimal? EntryZoneHigh, decimal? InvalidationPrice,
    IctScenarioState State, string RuleSetVersion, string ModelCode,
    string InvalidationRuleCode, string? InvalidationFeatureKey,
    IReadOnlyList<LiveIctScenarioFactorResponse> Factors,
    IReadOnlyList<LiveIctScenarioObjectiveResponse> Objectives);
public sealed record LiveIctInstrumentContextResponse(string RootSymbol,
    DateTimeOffset? LatestFinalizedBarUtc, string? ContractSymbol,
    IReadOnlyList<LiveIctFeatureResponse> Features,
    IReadOnlyList<LiveIctScenarioResponse> Scenarios, LiveFreshnessResponse Freshness,
    IReadOnlyList<string> Warnings);
public sealed record LiveIctContextResponse(DateTimeOffset AsOfUtc,
    IReadOnlyList<LiveIctInstrumentContextResponse> Instruments, bool IsSmtReady,
    IReadOnlyList<LiveIctFeatureResponse> CrossMarketSmt, IReadOnlyList<string> Warnings);
