using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public sealed record WeeklyScheduleOccurrence(
    DateTime LocalDateTime,
    DateTimeOffset ScheduledForUtc,
    DateOnly WeekStartDate,
    DateOnly WeekEndDate,
    bool WasInvalidLocalTimeAdjusted,
    bool WasAmbiguousLocalTime);

public sealed record WeeklyAutomationSettingsModel(
    Guid Id,
    bool IsEnabled,
    string TimeZoneId,
    DayOfWeek RunDay,
    TimeOnly RunTimeLocal,
    bool GenerateStatistics,
    bool GenerateAiAnalysis,
    WeeklyReviewAiOutputLanguage AiOutputLanguage,
    bool IncludeTradeNotes,
    bool IncludeJournalExcerpts,
    bool IncludeSetupDescriptions,
    bool IncludeMistakeNotes,
    bool SendInAppNotification,
    bool SendEmailNotification,
    bool MonthlyAiBudgetEnabled,
    decimal? MonthlyAiBudgetUsd,
    int MaxAutomaticAiAnalysesPerDay,
    IReadOnlyList<Guid> TradingAccountIds,
    DateTimeOffset? LastScheduledAt,
    DateTimeOffset? LastSuccessfulRunAt,
    DateTimeOffset? LastFailedRunAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record UpdateWeeklyAutomationSettingsCommand(
    bool IsEnabled,
    string TimeZoneId,
    DayOfWeek RunDay,
    TimeOnly RunTimeLocal,
    bool GenerateStatistics,
    bool GenerateAiAnalysis,
    WeeklyReviewAiOutputLanguage AiOutputLanguage,
    bool IncludeTradeNotes,
    bool IncludeJournalExcerpts,
    bool IncludeSetupDescriptions,
    bool IncludeMistakeNotes,
    bool SendInAppNotification,
    bool SendEmailNotification,
    bool MonthlyAiBudgetEnabled,
    decimal? MonthlyAiBudgetUsd,
    int MaxAutomaticAiAnalysesPerDay,
    IReadOnlyList<Guid> TradingAccountIds);

public sealed record WeeklyAutomationRunModel(
    Guid Id,
    Guid TradingAccountId,
    string AccountName,
    DateOnly WeekStartDate,
    DateOnly WeekEndDate,
    string TimeZoneId,
    WeeklyAutomationRunStatus Status,
    Guid? WeeklyReviewId,
    Guid? WeeklyReviewAiAnalysisId,
    bool StatisticsRequested,
    bool AiRequested,
    bool StatisticsCompleted,
    bool AiCompleted,
    DateTimeOffset ScheduledFor,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? ErrorCode,
    string? SafeFailureReason);

public sealed record AutomationRuntimeSettings(
    bool Enabled,
    TimeSpan SchedulerPollInterval,
    TimeSpan JobPollInterval,
    TimeSpan JobLeaseDuration,
    int SchedulerCatchUpDays,
    int MaxJobAttempts,
    int NotificationMaxAttempts,
    bool EmailEnabled,
    string EmailProvider,
    string FromAddress,
    string FromName);

public sealed record GenerateWeeklyReviewJobPayload(Guid AutomationRunId);
public sealed record DispatchNotificationJobPayload(Guid NotificationDeliveryId);

public sealed record NotificationModel(
    Guid Id,
    NotificationType Type,
    NotificationSeverity Severity,
    string Title,
    string Message,
    string? ActionUrl,
    bool IsRead,
    DateTimeOffset? ReadAt,
    Guid? RelatedWeeklyReviewId,
    Guid? RelatedWeeklyAiAnalysisId,
    Guid? RelatedAutomationRunId,
    DateTimeOffset CreatedAt);

public sealed record NotificationQuery(int Page, int PageSize, bool? IsRead, NotificationType? Type,
    DateTimeOffset? From, DateTimeOffset? To);

public sealed record NotificationDeliveryRequest(
    Guid NotificationId,
    Guid UserId,
    string Recipient,
    NotificationType Type,
    string Subject,
    string SafeSummary);

public sealed record NotificationProviderResult(string? ProviderMessageId);

public sealed record CreateNotificationCommand(
    Guid UserId,
    NotificationType Type,
    NotificationSeverity Severity,
    string Title,
    string Message,
    string? ActionUrl,
    Guid? WeeklyReviewId,
    Guid? AiAnalysisId,
    Guid? AutomationRunId,
    bool SendEmail);

public sealed record AiUsageQuery(DateOnly From, DateOnly To);

public sealed record AiUsageDayModel(DateOnly Date, int Analyses, int InputTokens, int OutputTokens,
    decimal? EstimatedCost);

public sealed record AiUsageGroupModel(string Key, int Analyses, int Failed, int InputTokens,
    int OutputTokens, decimal? EstimatedCost);

public sealed record AiUsageTelemetryModel(
    DateOnly From,
    DateOnly To,
    int TotalAnalyses,
    int CompletedAnalyses,
    int FailedAnalyses,
    decimal SuccessRate,
    decimal RetryRate,
    decimal SemanticRepairRate,
    int TotalInputTokens,
    int TotalOutputTokens,
    int TotalCachedInputTokens,
    decimal? EstimatedTotalCost,
    decimal? AverageProcessingDurationSeconds,
    IReadOnlyList<AiUsageDayModel> ByDay,
    IReadOnlyList<AiUsageGroupModel> ByModel,
    IReadOnlyList<AiUsageGroupModel> ByFailureCategory);
