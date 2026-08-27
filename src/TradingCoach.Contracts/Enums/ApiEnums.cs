using System.Text.Json.Serialization;

namespace TradingCoach.Contracts.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AccountType
{
    Personal,
    PropFirmChallenge,
    PropFirmEvaluation,
    Funded,
    Demo,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TradeDirection
{
    Long,
    Short,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TradeStatus
{
    Open,
    Closed,
    Cancelled,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TradeReviewStatus { Unreviewed, InReview, Reviewed, Frozen }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MistakeCategory
{
    Entry, Exit, RiskManagement, PositionSizing, Timing, PlanViolation, Fomo, RevengeTrading,
    Overtrading, MovingStop, EarlyExit, LateEntry, MissedConfirmation, TechnicalExecution, Psychology, Other,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MistakeSeverity { Low, Medium, High, Critical }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TradeChangeType
{
    ClassificationUpdated, SetupChanged, TagsChanged, MistakesChanged, JournalEntryAdded,
    JournalEntryUpdated, JournalEntryDeleted, ReviewStatusChanged, TradeFrozen, TradeUnfrozen,
    LogicalMetadataCorrected,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BulkClassificationOperation { AssignSetup, AssignSession, AssignBias, AssignFollowedPlan, AttachTag, SetReviewStatus }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TradingSession
{
    Unknown,
    Asia,
    London,
    NewYorkAm,
    NewYorkLunch,
    NewYorkPm,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MarketBias
{
    Unknown,
    Bullish,
    Bearish,
    Neutral,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ExecutionSide
{
    Buy,
    Sell,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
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

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum JournalEntryType
{
    PreTrade,
    DuringTrade,
    PostTrade,
    General,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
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

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportSource
{
    TradovateCsv,
    TopstepCsv,
    NinjaTraderCsv,
    InteractiveBrokersCsv,
    Manual,
    Unknown,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportStatus
{
    Pending,
    Processing,
    Completed,
    CompletedWithErrors,
    Failed,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportedExecutionStatus
{
    Parsed,
    Duplicate,
    Grouped,
    Skipped,
    Failed,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WeeklyReviewStatus
{
    Pending,
    CalculatingStatistics,
    StatisticsCompleted,
    AwaitingAiAnalysis,
    Completed,
    Failed,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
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

[JsonConverter(typeof(JsonStringEnumConverter))]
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

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FindingSeverity
{
    Informational,
    Low,
    Medium,
    High,
    Critical,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FindingSource
{
    StatisticsEngine,
    AiAgent,
    Manual,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WeeklyReviewAiAnalysisStatus { Pending, Running, Completed, Failed, Cancelled, Superseded }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WeeklyReviewAiOutputLanguage { English, Bulgarian }
public enum IctMarketAiAnalysisStatus { Pending, Running, Completed, Failed, Cancelled, Superseded }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WeeklyAutomationRunStatus
{
    Pending, GeneratingStatistics, StatisticsCompleted, GeneratingAi,
    Completed, CompletedWithoutAi, Failed, Cancelled,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NotificationType
{
    WeeklyReviewReady, WeeklyAiReviewReady, WeeklyAutomationPartialFailure,
    WeeklyAutomationFailed, AiAnalysisFailed, System,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NotificationSeverity { Informational, Success, Warning, Error }
