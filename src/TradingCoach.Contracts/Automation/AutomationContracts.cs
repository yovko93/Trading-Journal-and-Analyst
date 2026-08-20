using System.ComponentModel.DataAnnotations;
using TradingCoach.Contracts.Enums;

namespace TradingCoach.Contracts.Automation;

public sealed record UpdateWeeklyAutomationSettingsRequest
{
    public bool IsEnabled { get; init; }
    [Required, MaxLength(120)] public string TimeZoneId { get; init; } = "America/New_York";
    public DayOfWeek RunDay { get; init; } = DayOfWeek.Monday;
    public TimeOnly RunTimeLocal { get; init; } = new(8, 0);
    public bool GenerateStatistics { get; init; } = true;
    public bool GenerateAiAnalysis { get; init; } = true;
    public WeeklyReviewAiOutputLanguage AiOutputLanguage { get; init; } = WeeklyReviewAiOutputLanguage.Bulgarian;
    public bool IncludeTradeNotes { get; init; } = true;
    public bool IncludeJournalExcerpts { get; init; } = true;
    public bool IncludeSetupDescriptions { get; init; }
    public bool IncludeMistakeNotes { get; init; } = true;
    public bool SendInAppNotification { get; init; } = true;
    public bool SendEmailNotification { get; init; }
    public bool MonthlyAiBudgetEnabled { get; init; }
    [Range(typeof(decimal), "0.01", "1000000")] public decimal? MonthlyAiBudgetUsd { get; init; }
    [Range(1, 20)] public int MaxAutomaticAiAnalysesPerDay { get; init; } = 3;
    [MaxLength(100)] public IReadOnlyList<Guid> TradingAccountIds { get; init; } = [];
}

public sealed record WeeklyAutomationSettingsResponse(
    Guid Id, bool IsEnabled, string TimeZoneId, DayOfWeek RunDay, TimeOnly RunTimeLocal,
    bool GenerateStatistics, bool GenerateAiAnalysis, WeeklyReviewAiOutputLanguage AiOutputLanguage,
    bool IncludeTradeNotes, bool IncludeJournalExcerpts, bool IncludeSetupDescriptions,
    bool IncludeMistakeNotes, bool SendInAppNotification, bool SendEmailNotification,
    bool MonthlyAiBudgetEnabled, decimal? MonthlyAiBudgetUsd, int MaxAutomaticAiAnalysesPerDay,
    IReadOnlyList<Guid> TradingAccountIds, DateTimeOffset? LastScheduledAt,
    DateTimeOffset? LastSuccessfulRunAt, DateTimeOffset? LastFailedRunAt,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record WeeklyScheduleOccurrenceResponse(
    DateTime LocalDateTime, DateTimeOffset ScheduledForUtc, DateOnly WeekStartDate,
    DateOnly WeekEndDate, bool WasInvalidLocalTimeAdjusted, bool WasAmbiguousLocalTime);

public sealed record WeeklyAutomationRunResponse(
    Guid Id, Guid TradingAccountId, string AccountName, DateOnly WeekStartDate, DateOnly WeekEndDate,
    string TimeZoneId, WeeklyAutomationRunStatus Status, Guid? WeeklyReviewId,
    Guid? WeeklyReviewAiAnalysisId, bool StatisticsRequested, bool AiRequested,
    bool StatisticsCompleted, bool AiCompleted, DateTimeOffset ScheduledFor,
    DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, string? ErrorCode,
    string? SafeFailureReason);

public sealed record AiUsageDayResponse(DateOnly Date, int Analyses, int InputTokens,
    int OutputTokens, decimal? EstimatedCost);
public sealed record AiUsageGroupResponse(string Key, int Analyses, int Failed,
    int InputTokens, int OutputTokens, decimal? EstimatedCost);
public sealed record AiUsageTelemetryResponse(
    DateOnly From, DateOnly To, int TotalAnalyses, int CompletedAnalyses, int FailedAnalyses,
    decimal SuccessRate, decimal RetryRate, decimal SemanticRepairRate,
    int TotalInputTokens, int TotalOutputTokens, int TotalCachedInputTokens,
    decimal? EstimatedTotalCost, decimal? AverageProcessingDurationSeconds,
    IReadOnlyList<AiUsageDayResponse> ByDay, IReadOnlyList<AiUsageGroupResponse> ByModel,
    IReadOnlyList<AiUsageGroupResponse> ByFailureCategory);
