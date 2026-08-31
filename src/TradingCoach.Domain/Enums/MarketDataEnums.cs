namespace TradingCoach.Domain.Enums;

public enum MarketTimeframe
{
    OneSecond = 1,
    OneMinute = 60,
    TwoMinutes = 120,
    FiveMinutes = 300,
    FifteenMinutes = 900,
    OneHour = 3600,
    FourHours = 14400,
    OneDay = 86400,
    OneWeek = 604800,
}

public enum LiveConnectionState
{
    Disabled,
    Connecting,
    Authenticating,
    Subscribing,
    Recovering,
    Live,
    Stalled,
    Reconnecting,
    Faulted,
    Stopped,
}

public enum LiveMarketFreshnessStatus
{
    Live,
    Delayed,
    Recovering,
    Stale,
    MarketClosed,
    Disconnected,
}

public enum LiveAggressorSide
{
    None,
    Buy,
    Sell,
}

public enum LiveRecoveryMode
{
    None,
    IntradayReplay,
    HistoricalBackfill,
}

public enum FuturesRollRule
{
    Calendar,
    Volume,
    OpenInterest,
}

public enum FuturesContractSelection
{
    ExplicitContract,
    VolumeFrontMonth,
    CalendarFrontMonth,
    ProviderContinuous,
}

[Flags]
public enum MarketDataProviderCapabilities
{
    None = 0,
    HistoricalDefinitions = 1,
    HistoricalBars = 2,
    LiveTrades = 4,
    LiveBars = 8,
    MarketByPrice = 16,
    MarketByOrder = 32,
    ContinuousSymbology = 64,
    ParentSymbology = 128,
}

public enum MarketDataQualityStatus
{
    Valid,
    Suspect,
    Invalid,
    Incomplete,
}

public enum MarketDataIngestionType
{
    ContractCatalog,
    HistoricalBackfill,
    GapRepair,
    SyntheticFixture,
    LiveStream,
}

public enum MarketDataIngestionStatus
{
    Pending,
    Running,
    Completed,
    CompletedWithWarnings,
    Failed,
    Cancelled,
}

public enum MarketDataGapStatus
{
    Open,
    Repairing,
    Resolved,
    Ignored,
}

public enum MarketCalendarOverrideType
{
    Closed,
    EarlyClose,
    LateOpen,
    Custom,
}

public enum MarketDataJobType
{
    SynchronizeCatalog,
    HistoricalBackfill,
    RepairGap,
    LoadSyntheticFixture,
}

public enum MarketDataJobStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled,
}

public enum MarketReplaySpeed
{
    Immediate = 0,
    OneX = 1,
    FiveX = 5,
    TenX = 10,
    OneHundredX = 100,
}
