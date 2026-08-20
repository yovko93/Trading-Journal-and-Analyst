using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class WeeklyAutomationRun
{
    private WeeklyAutomationRun() { }

    public WeeklyAutomationRun(Guid userId, Guid tradingAccountId, DateOnly weekStartDate,
        string timeZoneId, bool statisticsRequested, bool aiRequested,
        DateTimeOffset scheduledFor, DateTimeOffset createdAt)
    {
        if (weekStartDate.DayOfWeek != DayOfWeek.Monday)
            throw new DomainValidationException("WeekStartDate must be a Monday.");
        Id = Guid.NewGuid();
        UserId = Guard.NotEmpty(userId, nameof(userId));
        TradingAccountId = Guard.NotEmpty(tradingAccountId, nameof(tradingAccountId));
        WeekStartDate = weekStartDate;
        WeekEndDate = weekStartDate.AddDays(6);
        TimeZoneId = Guard.Required(timeZoneId, nameof(timeZoneId));
        StatisticsRequested = statisticsRequested;
        AiRequested = aiRequested;
        ScheduledFor = Guard.Utc(scheduledFor);
        Status = WeeklyAutomationRunStatus.Pending;
        CreatedAt = Guard.Utc(createdAt);
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid TradingAccountId { get; private set; }
    public TradingAccount? TradingAccount { get; private set; }
    public DateOnly WeekStartDate { get; private set; }
    public DateOnly WeekEndDate { get; private set; }
    public string TimeZoneId { get; private set; } = string.Empty;
    public WeeklyAutomationRunStatus Status { get; private set; }
    public Guid? WeeklyReviewId { get; private set; }
    public WeeklyReview? WeeklyReview { get; private set; }
    public Guid? WeeklyReviewAiAnalysisId { get; private set; }
    public WeeklyReviewAiAnalysis? WeeklyReviewAiAnalysis { get; private set; }
    public bool StatisticsRequested { get; private set; }
    public bool AiRequested { get; private set; }
    public bool StatisticsCompleted { get; private set; }
    public bool AiCompleted { get; private set; }
    public DateTimeOffset ScheduledFor { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset? FailedAt { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? SafeFailureReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void StartStatistics(DateTimeOffset now)
    {
        if (Status is not (WeeklyAutomationRunStatus.Pending or WeeklyAutomationRunStatus.Failed))
            throw new DomainValidationException("Automation run cannot start statistics from its current state.");
        Status = WeeklyAutomationRunStatus.GeneratingStatistics;
        StartedAt ??= Guard.Utc(now);
        ErrorCode = null; SafeFailureReason = null; FailedAt = null; UpdatedAt = Guard.Utc(now);
    }

    public void CompleteStatistics(Guid weeklyReviewId, DateTimeOffset now)
    {
        WeeklyReviewId = Guard.NotEmpty(weeklyReviewId, nameof(weeklyReviewId));
        StatisticsCompleted = true;
        Status = WeeklyAutomationRunStatus.StatisticsCompleted;
        UpdatedAt = Guard.Utc(now);
    }

    public void StartAi(Guid analysisId, DateTimeOffset now)
    {
        if (!StatisticsCompleted) throw new DomainValidationException("Statistics must complete before AI is queued.");
        WeeklyReviewAiAnalysisId = Guard.NotEmpty(analysisId, nameof(analysisId));
        Status = WeeklyAutomationRunStatus.GeneratingAi;
        UpdatedAt = Guard.Utc(now);
    }

    public void Complete(DateTimeOffset now)
    {
        StatisticsCompleted = true; AiCompleted = true;
        Status = WeeklyAutomationRunStatus.Completed;
        CompletedAt = Guard.Utc(now); UpdatedAt = CompletedAt.Value;
        ErrorCode = null; SafeFailureReason = null; FailedAt = null;
    }

    public void CompleteWithoutAi(string? errorCode, string? safeReason, DateTimeOffset now)
    {
        StatisticsCompleted = true; AiCompleted = false;
        Status = WeeklyAutomationRunStatus.CompletedWithoutAi;
        ErrorCode = Guard.Optional(errorCode); SafeFailureReason = Guard.Optional(safeReason);
        CompletedAt = Guard.Utc(now); UpdatedAt = CompletedAt.Value;
    }

    public void Fail(string errorCode, string safeReason, DateTimeOffset now)
    {
        Status = WeeklyAutomationRunStatus.Failed;
        ErrorCode = Guard.Required(errorCode, nameof(errorCode));
        SafeFailureReason = Guard.Required(safeReason, nameof(safeReason));
        FailedAt = Guard.Utc(now); UpdatedAt = FailedAt.Value;
    }

    public void ResetIncompleteStage(DateTimeOffset now)
    {
        if (Status is not (WeeklyAutomationRunStatus.Failed or WeeklyAutomationRunStatus.CompletedWithoutAi))
            throw new DomainValidationException("Only failed or partially completed automation may be retried.");
        Status = StatisticsCompleted ? WeeklyAutomationRunStatus.StatisticsCompleted : WeeklyAutomationRunStatus.Pending;
        ErrorCode = null; SafeFailureReason = null; FailedAt = null; CompletedAt = null; UpdatedAt = Guard.Utc(now);
    }
}
