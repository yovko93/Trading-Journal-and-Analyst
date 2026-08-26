namespace TradingCoach.Domain.Enums;

public enum IctAnalysisRunStatus
{
    Pending,
    Running,
    Completed,
    CompletedWithWarnings,
    Failed,
    Cancelled,
}

public enum IctDirection
{
    Bullish,
    Bearish,
    Neutral,
}

public enum IctFeatureState
{
    Detected,
    Confirmed,
    Mitigated,
    Invalidated,
    Expired,
}

public enum IctFeatureType
{
    SwingHigh,
    SwingLow,
    EqualHighs,
    EqualLows,
    PreviousDayHigh,
    PreviousDayLow,
    PreviousDayOpen,
    PreviousDayClose,
    PreviousWeekHigh,
    PreviousWeekLow,
    PreviousWeekOpen,
    PreviousWeekClose,
    SessionHigh,
    SessionLow,
    MidnightOpen,
    NewYork0930Open,
    NewYork1000Open,
    DailyOpen,
    WeeklyOpen,
    LiquiditySweep,
    AsiaHighSweep,
    AsiaLowSweep,
    LondonHighSweep,
    LondonLowSweep,
    PreviousDayHighSweep,
    PreviousDayLowSweep,
    PreviousWeekHighSweep,
    PreviousWeekLowSweep,
    Displacement,
    FairValueGap,
    InverseFairValueGap,
    BreakOfStructure,
    MarketStructureShift,
    ChangeInStateOfDelivery,
    OrderBlock,
    Breaker,
    DealingRange,
    Premium,
    Equilibrium,
    Discount,
    OteZone,
    SmtDivergence,
}

public enum IctEvidenceRole
{
    Anchor,
    Trigger,
    Confirmation,
    Boundary,
    Invalidation,
    Context,
}

public enum LiquidityType
{
    SwingHigh,
    SwingLow,
    EqualHighs,
    EqualLows,
    PreviousDayHigh,
    PreviousDayLow,
    PreviousWeekHigh,
    PreviousWeekLow,
    AsiaHigh,
    AsiaLow,
    LondonHigh,
    LondonLow,
    SessionHigh,
    SessionLow,
}

public enum IctFvgState
{
    Open,
    PartiallyMitigated,
    ConsequentEncroachmentReached,
    FullyMitigated,
    Invalidated,
}

public enum IctOrderBlockState
{
    Active,
    Touched,
    Mitigated,
    Invalidated,
}

public enum IctStructureState
{
    Bullish,
    Bearish,
    Neutral,
}

public enum IctPriceLocation
{
    Premium,
    Equilibrium,
    Discount,
}

public enum IctScenarioType
{
    BullishContinuation,
    BearishContinuation,
    BullishReversal,
    BearishReversal,
    NoTrade,
}

public enum IctScenarioState
{
    Watching,
    Eligible,
    Triggered,
    Invalidated,
    Completed,
    Expired,
    NoTrade,
}

public enum IctScenarioOutcomeStatus
{
    NotTriggered,
    TargetReached,
    Invalidated,
    Expired,
    Ambiguous,
}

public enum IctWarningCode
{
    MarketDataGap,
    ContractRollBoundary,
    InsufficientHistory,
    MissingComparableSmtInstrument,
    UnconfirmedSwing,
    MissingSessionBars,
    UnknownHolidaySchedule,
}
