using System.ComponentModel.DataAnnotations;

namespace TradingCoach.Contracts.MarketData;

public enum MarketTimeframe { OneSecond = 1, OneMinute = 60, TwoMinutes = 120, FiveMinutes = 300, FifteenMinutes = 900, OneHour = 3600, FourHours = 14400, OneDay = 86400, OneWeek = 604800 }
public enum FuturesRollRule { Calendar, Volume, OpenInterest }
public enum FuturesContractSelection { ExplicitContract, VolumeFrontMonth, CalendarFrontMonth, ProviderContinuous }
public enum MarketDataQualityStatus { Valid, Suspect, Invalid, Incomplete }
public enum MarketDataJobType { SynchronizeCatalog, HistoricalBackfill, RepairGap, LoadSyntheticFixture }
public enum MarketDataJobStatus { Pending, Running, Completed, Failed, Cancelled }
public enum MarketDataIngestionType { ContractCatalog, HistoricalBackfill, GapRepair, SyntheticFixture, LiveStream }
public enum MarketDataIngestionStatus { Pending, Running, Completed, CompletedWithWarnings, Failed, Cancelled }
public enum MarketDataGapStatus { Open, Repairing, Resolved, Ignored }

public sealed class RequestMarketDataBackfill
{
    [Required, StringLength(32)] public required string Symbol { get; init; }
    public DateTimeOffset From { get; init; }
    public DateTimeOffset To { get; init; }
    public MarketTimeframe Timeframe { get; init; } = MarketTimeframe.OneMinute;
    public FuturesContractSelection ContractSelection { get; init; } = FuturesContractSelection.VolumeFrontMonth;
    public bool ForceRefresh { get; init; }
    [StringLength(32)] public string? ExplicitContract { get; init; }
    public FuturesRollRule RollRule { get; init; } = FuturesRollRule.Volume;
}

public sealed record FuturesProductResponse(Guid Id, string RootSymbol, string Name, string Exchange,
    string Currency, decimal TickSize, decimal TickValue, decimal PointValue, bool IsActive);
public sealed record FuturesContractResponse(Guid Id, string RootSymbol, string Symbol, string ProviderSymbol,
    DateTimeOffset ExpirationAt, long? ProviderInstrumentId, bool IsActive);
public sealed record CurrentContractResponse(FuturesContractResponse Contract, FuturesRollRule RequestedRule,
    FuturesRollRule RuleUsed, bool UsedFallback, string? PreviousContractSymbol, string? NextContractSymbol);
public sealed record MarketBarResponse(Guid Id, string RootSymbol, string ContractSymbol,
    MarketTimeframe Timeframe, DateTimeOffset OpenTimeUtc, DateTimeOffset CloseTimeUtc,
    decimal Open, decimal High, decimal Low, decimal Close, decimal Volume,
    MarketDataQualityStatus QualityStatus, string AlignmentProfile,
    bool IsFirstBarAfterRoll, string? PreviousContractSymbol);
public sealed record MarketDataJobResponse(Guid Id, MarketDataJobType Type, MarketDataJobStatus Status,
    Guid? IngestionRunId, int AttemptCount, int ProcessedCount, int TotalCount,
    string? ErrorCode, string? SafeFailureReason, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt);
public sealed record MarketDataIngestionResponse(Guid Id, string Provider, MarketDataIngestionType Type,
    string RootSymbol, MarketTimeframe Timeframe, MarketDataIngestionStatus Status,
    int ProviderRecordCount, int InsertedCount, int UpdatedCount, int DuplicateCount,
    int RejectedCount, int GapCount, string? ErrorCode, string? SafeFailureReason,
    DateTimeOffset StartedAt, DateTimeOffset? CompletedAt);
public sealed record MarketDataGapResponse(Guid Id, string RootSymbol, string ContractSymbol,
    MarketTimeframe Timeframe, DateTimeOffset FromUtc, DateTimeOffset ToUtc,
    int ExpectedMissingBars, MarketDataGapStatus Status, DateTimeOffset DetectedAt, DateTimeOffset? ResolvedAt);
public sealed record MarketDataDiagnosticsResponse(bool ProviderEnabled, string ProviderName, string Dataset,
    IReadOnlyDictionary<string, DateTimeOffset?> LatestBars, DateTimeOffset? LatestSuccessfulIngestion,
    int UnresolvedGapCount, int SuspectBarCount, int InvalidBarCount, DateTimeOffset? ContractCatalogLastUpdated);
