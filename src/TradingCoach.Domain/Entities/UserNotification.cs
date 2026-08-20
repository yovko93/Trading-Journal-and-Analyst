using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class UserNotification
{
    private readonly List<NotificationDelivery> _deliveries = [];
    private UserNotification() { }
    public UserNotification(Guid userId, NotificationType type, NotificationSeverity severity, string title,
        string message, string? actionUrl, Guid? weeklyReviewId, Guid? aiAnalysisId,
        Guid? automationRunId, DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid(); UserId = Guard.NotEmpty(userId, nameof(userId));
        Type = Guard.Defined(type, nameof(type)); Severity = Guard.Defined(severity, nameof(severity));
        Title = Guard.Required(title, nameof(title)); Message = Guard.Required(message, nameof(message));
        ActionUrl = Guard.Optional(actionUrl); RelatedWeeklyReviewId = weeklyReviewId;
        RelatedWeeklyAiAnalysisId = aiAnalysisId; RelatedAutomationRunId = automationRunId;
        CreatedAt = Guard.Utc(createdAt);
    }
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public NotificationType Type { get; private set; }
    public NotificationSeverity Severity { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public string? ActionUrl { get; private set; }
    public bool IsRead { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }
    public Guid? RelatedWeeklyReviewId { get; private set; }
    public Guid? RelatedWeeklyAiAnalysisId { get; private set; }
    public Guid? RelatedAutomationRunId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyCollection<NotificationDelivery> Deliveries => _deliveries;
    public void MarkRead(DateTimeOffset now) { if (IsRead) return; IsRead = true; ReadAt = Guard.Utc(now); }
    public void AddDelivery(NotificationDelivery delivery) => _deliveries.Add(delivery);
}

public sealed class NotificationDelivery
{
    private NotificationDelivery() { }
    public NotificationDelivery(Guid notificationId, NotificationChannel channel, int maxAttempts,
        DateTimeOffset createdAt, bool delivered = false)
    {
        if (maxAttempts is < 1 or > 20)
            throw new DomainValidationException("MaxAttempts must be between 1 and 20.");
        Id = Guid.NewGuid(); UserNotificationId = Guard.NotEmpty(notificationId, nameof(notificationId));
        Channel = Guard.Defined(channel, nameof(channel)); MaxAttempts = maxAttempts;
        Status = delivered ? NotificationDeliveryStatus.Sent : NotificationDeliveryStatus.Pending;
        CreatedAt = Guard.Utc(createdAt); SentAt = delivered ? CreatedAt : null;
    }
    public Guid Id { get; private set; }
    public Guid UserNotificationId { get; private set; }
    public UserNotification? UserNotification { get; private set; }
    public NotificationChannel Channel { get; private set; }
    public NotificationDeliveryStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }
    public string? ProviderMessageId { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? SafeFailureReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public DateTimeOffset? FailedAt { get; private set; }

    public void BeginAttempt(DateTimeOffset now) { AttemptCount++; NextAttemptAt = null; FailedAt = null; _ = Guard.Utc(now); }
    public void Sent(string? providerMessageId, DateTimeOffset now) { Status = NotificationDeliveryStatus.Sent; ProviderMessageId = Guard.Optional(providerMessageId); SentAt = Guard.Utc(now); ErrorCode = null; SafeFailureReason = null; }
    public void Retry(string code, string reason, DateTimeOffset next) { Status = NotificationDeliveryStatus.Pending; ErrorCode = Guard.Required(code, nameof(code)); SafeFailureReason = Guard.Required(reason, nameof(reason)); NextAttemptAt = Guard.Utc(next); }
    public void Fail(string code, string reason, DateTimeOffset now) { Status = NotificationDeliveryStatus.Failed; ErrorCode = Guard.Required(code, nameof(code)); SafeFailureReason = Guard.Required(reason, nameof(reason)); FailedAt = Guard.Utc(now); }
    public void Disable(string reason, DateTimeOffset now) { Status = NotificationDeliveryStatus.Disabled; ErrorCode = "EMAIL_DISABLED"; SafeFailureReason = Guard.Required(reason, nameof(reason)); FailedAt = Guard.Utc(now); }
}
