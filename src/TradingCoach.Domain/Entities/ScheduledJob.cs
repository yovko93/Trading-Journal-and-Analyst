using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class ScheduledJob
{
    private ScheduledJob() { }
    public ScheduledJob(Guid userId, ScheduledJobType jobType, string scheduleKey, DateTimeOffset scheduledFor,
        string payloadJson, int maxAttempts, DateTimeOffset createdAt)
    {
        if (maxAttempts is < 1 or > 20) throw new DomainValidationException("MaxAttempts must be between 1 and 20.");
        Id = Guid.NewGuid(); UserId = Guard.NotEmpty(userId, nameof(userId));
        JobType = Guard.Defined(jobType, nameof(jobType)); Status = ScheduledJobStatus.Pending;
        ScheduleKey = Guard.Required(scheduleKey, nameof(scheduleKey)); ScheduledFor = Guard.Utc(scheduledFor);
        PayloadJson = Guard.Required(payloadJson, nameof(payloadJson)); MaxAttempts = maxAttempts;
        CreatedAt = Guard.Utc(createdAt); UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public ScheduledJobType JobType { get; private set; }
    public ScheduledJobStatus Status { get; private set; }
    public string ScheduleKey { get; private set; } = string.Empty;
    public DateTimeOffset ScheduledFor { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset? FailedAt { get; private set; }
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }
    public string? LeaseOwner { get; private set; }
    public DateTimeOffset? LeaseAcquiredAt { get; private set; }
    public DateTimeOffset? LeaseExpiresAt { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? SafeFailureReason { get; private set; }
    public string PayloadJson { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public bool TryClaim(string owner, DateTimeOffset now, TimeSpan leaseDuration)
    {
        var utc = Guard.Utc(now);
        var eligible = Status == ScheduledJobStatus.Pending && ScheduledFor <= utc
            && (NextAttemptAt is null || NextAttemptAt <= utc)
            || Status == ScheduledJobStatus.Running && LeaseExpiresAt <= utc;
        if (!eligible || AttemptCount >= MaxAttempts || leaseDuration <= TimeSpan.Zero) return false;
        Status = ScheduledJobStatus.Running; AttemptCount++; LeaseOwner = Guard.Required(owner, nameof(owner));
        LeaseAcquiredAt = utc; LeaseExpiresAt = utc.Add(leaseDuration); StartedAt ??= utc;
        NextAttemptAt = null; ErrorCode = null; SafeFailureReason = null; UpdatedAt = utc; return true;
    }

    public bool IsLeasedBy(string owner, DateTimeOffset now) => Status == ScheduledJobStatus.Running
        && LeaseOwner == owner && LeaseExpiresAt > Guard.Utc(now);

    public void Complete(DateTimeOffset now)
    {
        RequireRunning(); Status = ScheduledJobStatus.Completed; CompletedAt = Guard.Utc(now);
        UpdatedAt = CompletedAt.Value; ReleaseLease();
    }

    public void ScheduleRetry(string errorCode, string safeReason, DateTimeOffset nextAttemptAt, DateTimeOffset now)
    {
        RequireRunning();
        if (AttemptCount >= MaxAttempts) { Fail(errorCode, safeReason, now); return; }
        Status = ScheduledJobStatus.Pending; ErrorCode = Guard.Required(errorCode, nameof(errorCode));
        SafeFailureReason = Guard.Required(safeReason, nameof(safeReason)); NextAttemptAt = Guard.Utc(nextAttemptAt);
        UpdatedAt = Guard.Utc(now); ReleaseLease();
    }

    public void Fail(string errorCode, string safeReason, DateTimeOffset now)
    {
        if (Status is not (ScheduledJobStatus.Pending or ScheduledJobStatus.Running))
            throw new DomainValidationException("Only pending or running scheduled jobs may fail.");
        Status = ScheduledJobStatus.Failed; ErrorCode = Guard.Required(errorCode, nameof(errorCode));
        SafeFailureReason = Guard.Required(safeReason, nameof(safeReason)); FailedAt = Guard.Utc(now);
        UpdatedAt = FailedAt.Value; ReleaseLease();
    }

    public void ResetForRetry(DateTimeOffset now)
    {
        if (Status != ScheduledJobStatus.Failed) throw new DomainValidationException("Only failed scheduled jobs may be retried.");
        Status = ScheduledJobStatus.Pending; AttemptCount = 0; NextAttemptAt = null; ErrorCode = null;
        SafeFailureReason = null; FailedAt = null; CompletedAt = null; UpdatedAt = Guard.Utc(now); ReleaseLease();
    }

    private void RequireRunning() { if (Status != ScheduledJobStatus.Running) throw new DomainValidationException("Scheduled job must be running."); }
    private void ReleaseLease() { LeaseOwner = null; LeaseAcquiredAt = null; LeaseExpiresAt = null; }
}
