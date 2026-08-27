namespace TradingCoach.Domain.Enums;

public enum AccountType
{
    Personal,
    PropFirmChallenge,
    PropFirmEvaluation,
    Funded,
    Demo,
}

public enum TradeDirection
{
    Long,
    Short,
}

public enum TradeStatus
{
    Open,
    Closed,
    Cancelled,
}

public enum TradeReviewStatus
{
    Unreviewed,
    InReview,
    Reviewed,
    Frozen,
}

public enum MistakeCategory
{
    Entry,
    Exit,
    RiskManagement,
    PositionSizing,
    Timing,
    PlanViolation,
    Fomo,
    RevengeTrading,
    Overtrading,
    MovingStop,
    EarlyExit,
    LateEntry,
    MissedConfirmation,
    TechnicalExecution,
    Psychology,
    Other,
}

public enum MistakeSeverity
{
    Low,
    Medium,
    High,
    Critical,
}

public enum TradeChangeType
{
    ClassificationUpdated,
    SetupChanged,
    TagsChanged,
    MistakesChanged,
    JournalEntryAdded,
    JournalEntryUpdated,
    JournalEntryDeleted,
    ReviewStatusChanged,
    TradeFrozen,
    TradeUnfrozen,
    LogicalMetadataCorrected,
}

public enum TradingSession
{
    Unknown,
    Asia,
    London,
    NewYorkAm,
    NewYorkLunch,
    NewYorkPm,
}

public enum MarketBias
{
    Unknown,
    Bullish,
    Bearish,
    Neutral,
}

public enum ExecutionSide
{
    Buy,
    Sell,
}

public enum ExecutionType
{
    Entry,
    Exit,
    StopLoss,
    TakeProfit,
    ScaleIn,
    ScaleOut,
    Unknown,
}

public enum JournalEntryType
{
    PreTrade,
    DuringTrade,
    PostTrade,
    General,
}

public enum TraderEmotion
{
    Neutral,
    Calm,
    Confident,
    Fearful,
    Anxious,
    Impatient,
    Fomo,
    Revenge,
    Greedy,
    Frustrated,
    Overconfident,
    Tired,
}

public enum ScreenshotType
{
    BeforeEntry,
    DuringTrade,
    AfterExit,
    Analysis,
    Other,
}

public enum ImportSource
{
    TradovateCsv,
    TopstepCsv,
    NinjaTraderCsv,
    InteractiveBrokersCsv,
    Manual,
    Unknown,
}

public enum ImportStatus
{
    Pending,
    Processing,
    Completed,
    CompletedWithErrors,
    Failed,
}

public enum ImportedExecutionStatus
{
    Parsed,
    Duplicate,
    Grouped,
    Skipped,
    Failed,
}

public enum WeeklyReviewStatus
{
    Pending,
    CalculatingStatistics,
    StatisticsCompleted,
    AwaitingAiAnalysis,
    Completed,
    Failed,
}

public enum WeeklyBreakdownDimension
{
    Instrument,
    Contract,
    Setup,
    Session,
    Weekday,
    EntryHour,
    ExitHour,
    Direction,
    PlanAdherence,
    Emotion,
}

public enum FindingSource
{
    StatisticsEngine,
    AiAgent,
    Manual,
}

public enum WeeklyFindingType
{
    Strength,
    Weakness,
    RuleViolation,
    BehavioralPattern,
    RiskIssue,
    SetupPerformance,
    TimingPattern,
    Recommendation,
}

public enum FindingSeverity
{
    Informational,
    Low,
    Medium,
    High,
    Critical,
}

public enum AgentType
{
    WeeklyTradingReview,
    DailyMarketAnalysis,
    TradeScreenshotAnalysis,
    Unknown,
}

public enum AgentRunStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled,
}

public enum WeeklyReviewAiAnalysisStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled,
    Superseded,
}

public enum IctMarketAiAnalysisStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled,
    Superseded,
}

public enum WeeklyReviewAiOutputLanguage
{
    English,
    Bulgarian,
}

public enum AiProviderFailureCategory
{
    ProviderUnavailable,
    RateLimited,
    TimedOut,
    AuthenticationFailed,
    InsufficientCredits,
    SpendLimitReached,
    InvalidConfiguration,
    InvalidRequest,
    ModelUnavailable,
    StructuredOutputInvalid,
    SemanticValidationFailed,
    Cancelled,
    Unknown,
}

public enum ScheduledJobType
{
    GenerateWeeklyReview,
    DispatchNotification,
}

public enum ScheduledJobStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled,
}

public enum WeeklyAutomationRunStatus
{
    Pending,
    GeneratingStatistics,
    StatisticsCompleted,
    GeneratingAi,
    Completed,
    CompletedWithoutAi,
    Failed,
    Cancelled,
}

public enum NotificationType
{
    WeeklyReviewReady,
    WeeklyAiReviewReady,
    WeeklyAutomationPartialFailure,
    WeeklyAutomationFailed,
    AiAnalysisFailed,
    System,
}

public enum NotificationSeverity
{
    Informational,
    Success,
    Warning,
    Error,
}

public enum NotificationChannel
{
    InApp,
    Email,
}

public enum NotificationDeliveryStatus
{
    Pending,
    Sent,
    Failed,
    Disabled,
}

public enum NotificationFailureCategory
{
    Transient,
    Permanent,
    Configuration,
}
