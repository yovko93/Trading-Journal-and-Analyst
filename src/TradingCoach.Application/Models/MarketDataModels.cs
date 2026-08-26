using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public sealed record MarketInstrumentDefinition(
    string RootSymbol,
    string RawSymbol,
    string ProviderSymbol,
    long? ProviderInstrumentId,
    string InstrumentClass,
    DateTimeOffset ExpirationAt,
    DateTimeOffset? FirstTradeAt,
    DateTimeOffset? LastTradeAt,
    decimal? MinimumPriceIncrement,
    DateTimeOffset EffectiveFrom);

public sealed record InstrumentDefinitionQuery(
    IReadOnlyCollection<string> ParentSymbols,
    DateTimeOffset AsOf,
    string Dataset = "GLBX.MDP3");

public sealed record HistoricalBarsRequest(
    string Symbol,
    DateTimeOffset From,
    DateTimeOffset To,
    MarketTimeframe Timeframe,
    string InputSymbology,
    string Dataset,
    int Limit);

public sealed record MarketBarRecord(
    string ContractSymbol,
    long? ProviderInstrumentId,
    DateTimeOffset OpenTimeUtc,
    DateTimeOffset CloseTimeUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal Volume,
    DateTimeOffset ProviderUpdatedAt,
    string? ProviderRequestId = null);

public sealed record LiveMarketDataSubscription(
    string Symbol, MarketTimeframe Timeframe, DateTimeOffset? From = null);

public abstract record MarketDataEvent(DateTimeOffset TimestampUtc, string ContractSymbol);
public sealed record BarClosedMarketDataEvent(MarketBarDto Bar)
    : MarketDataEvent(Bar.CloseTimeUtc, Bar.ContractSymbol);
public sealed record InstrumentDefinitionUpdatedMarketDataEvent(
    DateTimeOffset Timestamp, string Symbol, long? ProviderInstrumentId)
    : MarketDataEvent(Timestamp, Symbol);
public sealed record ContractRolledMarketDataEvent(
    DateTimeOffset Timestamp, string PreviousContract, string NewContract, FuturesRollRule Rule)
    : MarketDataEvent(Timestamp, NewContract);

public sealed record CmeContractSymbol(
    string RootSymbol, string MonthCode, int MonthNumber, int Year, string Symbol);

public sealed record ContinuousContractReference(string RootSymbol, FuturesRollRule RollRule, int Rank)
{
    public string ProviderSymbol => $"{RootSymbol.ToUpperInvariant()}.{RollRule switch
    {
        FuturesRollRule.Calendar => "c",
        FuturesRollRule.Volume => "v",
        FuturesRollRule.OpenInterest => "n",
        _ => throw new ArgumentOutOfRangeException(nameof(RollRule)),
    }}.{Rank}";
}

public enum CandleAlignmentKind
{
    Utc,
    TradingTimeZone,
}

public sealed record CandleAlignmentProfile(
    string Code, CandleAlignmentKind Kind, string TimeZoneId, TimeOnly AnchorLocal)
{
    public static CandleAlignmentProfile ProviderUtc { get; } =
        new("provider-utc", CandleAlignmentKind.Utc, "UTC", TimeOnly.MinValue);
    public static CandleAlignmentProfile NewYorkAnalytical { get; } =
        new("new-york-analytical", CandleAlignmentKind.TradingTimeZone, "America/New_York", TimeOnly.MinValue);
}

public sealed record MarketBarValue(
    Guid FuturesProductId,
    Guid FuturesContractId,
    string ContractSymbol,
    MarketTimeframe Timeframe,
    DateTimeOffset OpenTimeUtc,
    DateTimeOffset CloseTimeUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal Volume,
    MarketDataQualityStatus QualityStatus = MarketDataQualityStatus.Valid,
    string AlignmentProfile = "provider-utc");

public sealed record MarketBarAggregationContext(CandleAlignmentProfile Alignment, bool MarkIncompleteBuckets = true);

public sealed record MarketBarValidationResult(
    MarketDataQualityStatus Status, IReadOnlyList<string> ErrorCodes)
{
    public bool IsUsable => Status is MarketDataQualityStatus.Valid or MarketDataQualityStatus.Suspect;
}

public sealed record TradingDay(
    DateOnly UtcDate, DateOnly NewYorkDate, DateOnly CmeTradingDate,
    bool IsMaintenanceBreak, bool IsTradingDay);

public sealed record MarketSessionDefinition(
    string Code, string DisplayName, string TimeZoneId,
    TimeOnly StartLocal, TimeOnly EndLocal, bool CrossesMidnight);

public sealed record MarketSessionWindow(
    string Code, DateTimeOffset OpensAtUtc, DateTimeOffset ClosesAtUtc, bool IsEarlyClose = false);

public static class MarketSessionCatalog
{
    public static readonly IReadOnlyList<MarketSessionDefinition> Analytical =
    [
        new("Asia", "Asia", "America/New_York", new(20, 0), new(0, 0), true),
        new("London", "London", "America/New_York", new(2, 0), new(5, 0), false),
        new("NewYorkPreMarket", "New York pre-market", "America/New_York", new(7, 0), new(9, 30), false),
        new("NewYorkAM", "New York AM", "America/New_York", new(9, 30), new(12, 0), false),
        new("NewYorkLunch", "New York lunch", "America/New_York", new(12, 0), new(13, 30), false),
        new("NewYorkPM", "New York PM", "America/New_York", new(13, 30), new(16, 0), false),
    ];

    public static readonly IReadOnlyDictionary<string, TimeOnly> ReferenceTimes =
        new Dictionary<string, TimeOnly>(StringComparer.OrdinalIgnoreCase)
        {
            ["MidnightOpen"] = new(0, 0), ["NewYorkCashOpen"] = new(9, 30),
            ["TenAm"] = new(10, 0), ["Noon"] = new(12, 0),
        };
}

public sealed record MarketCalendarOverrideValue(
    string Product, DateOnly Date, MarketCalendarOverrideType Type,
    TimeOnly? OpenLocal, TimeOnly? CloseLocal, string TimeZoneId);

public sealed record MarketDataGapCandidate(
    Guid FuturesContractId, MarketTimeframe Timeframe, DateTimeOffset FromUtc,
    DateTimeOffset ToUtc, int ExpectedMissingBars);

public sealed record MarketDataGapDetectionRequest(
    Guid FuturesContractId,
    string Product,
    MarketTimeframe Timeframe,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    IReadOnlyCollection<DateTimeOffset> PresentOpenTimes,
    IReadOnlyCollection<MarketCalendarOverrideValue> CalendarOverrides);

public sealed record InstrumentCatalogSyncRequest(
    IReadOnlyCollection<string> RootSymbols, DateTimeOffset AsOf);
public sealed record InstrumentCatalogSyncResult(int Received, int Inserted, int Updated, int IgnoredSpreads);

public sealed record MarketDataBackfillRequest(
    string RootSymbol,
    DateTimeOffset From,
    DateTimeOffset To,
    MarketTimeframe Timeframe,
    FuturesContractSelection ContractSelection,
    bool ForceRefresh = false,
    string? ExplicitContract = null,
    FuturesRollRule RollRule = FuturesRollRule.Volume);

public sealed record MarketDataBackfillResult(
    Guid IngestionRunId, int ProviderRecords, int Inserted, int Updated,
    int Duplicates, int Rejected, int Gaps, bool CompletedWithWarnings);

public sealed record MarketDataGapRepairResult(Guid GapId, bool Resolved, int Inserted, int RemainingMissingBars);

public sealed record MarketBarQuery(
    string Symbol, DateTimeOffset From, DateTimeOffset To, MarketTimeframe Timeframe,
    FuturesRollRule RollRule, int Limit, CandleAlignmentProfile? Alignment = null);

public sealed record MarketBarDto(
    Guid Id,
    string RootSymbol,
    string ContractSymbol,
    MarketTimeframe Timeframe,
    DateTimeOffset OpenTimeUtc,
    DateTimeOffset CloseTimeUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal Volume,
    MarketDataQualityStatus QualityStatus,
    string AlignmentProfile,
    bool IsFirstBarAfterRoll,
    string? PreviousContractSymbol);

public sealed record MarketReplayRequest(
    string Symbol, DateTimeOffset From, DateTimeOffset To, MarketTimeframe Timeframe,
    FuturesRollRule RollRule, MarketReplaySpeed Speed);

public sealed record FuturesProductModel(
    Guid Id, string RootSymbol, string Name, string Exchange, string Currency,
    decimal TickSize, decimal TickValue, decimal PointValue, bool IsActive);

public sealed record FuturesContractModel(
    Guid Id, string RootSymbol, string Symbol, string ProviderSymbol, DateTimeOffset ExpirationAt,
    long? ProviderInstrumentId, bool IsActive);

public sealed record ResolvedContractModel(
    FuturesContractModel Contract, FuturesRollRule RequestedRule, FuturesRollRule RuleUsed,
    bool UsedFallback, string? PreviousContractSymbol, string? NextContractSymbol);

public sealed record MarketDataJobModel(
    Guid Id, MarketDataJobType Type, MarketDataJobStatus Status, Guid? IngestionRunId,
    int AttemptCount, int ProcessedCount, int TotalCount, string? ErrorCode,
    string? SafeFailureReason, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt);

public sealed record MarketDataIngestionModel(
    Guid Id, string Provider, MarketDataIngestionType Type, string RootSymbol,
    MarketTimeframe Timeframe, MarketDataIngestionStatus Status, int ProviderRecordCount,
    int InsertedCount, int UpdatedCount, int DuplicateCount, int RejectedCount,
    int GapCount, string? ErrorCode, string? SafeFailureReason, DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt);

public sealed record MarketDataGapModel(
    Guid Id, string RootSymbol, string ContractSymbol, MarketTimeframe Timeframe,
    DateTimeOffset FromUtc, DateTimeOffset ToUtc, int ExpectedMissingBars,
    MarketDataGapStatus Status, DateTimeOffset DetectedAt, DateTimeOffset? ResolvedAt);

public sealed record MarketDataDiagnosticsModel(
    bool ProviderEnabled, string ProviderName, string Dataset,
    IReadOnlyDictionary<string, DateTimeOffset?> LatestBars,
    DateTimeOffset? LatestSuccessfulIngestion,
    int UnresolvedGapCount, int SuspectBarCount, int InvalidBarCount,
    DateTimeOffset? ContractCatalogLastUpdated);

public sealed class MarketDataRuntimeSettings
{
    public bool Enabled { get; init; }
    public string ProviderName { get; init; } = "Databento";
    public string Dataset { get; init; } = "GLBX.MDP3";
    public int MaximumBackfillDaysPerRequest { get; init; } = 31;
    public int MaximumBarsPerRequest { get; init; } = 100_000;
    public int MaximumReturnedBars { get; init; } = 5_000;
    public int MaximumConcurrentProviderRequests { get; init; } = 2;
    public TimeSpan ProviderRequestTimeout { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan JobPollInterval { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan JobLeaseDuration { get; init; } = TimeSpan.FromMinutes(5);
    public int MaxJobAttempts { get; init; } = 3;
    public bool SyntheticFixtureEnabled { get; init; }
    public int? OneMinuteRetentionDays { get; init; }
}
