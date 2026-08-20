using TradingCoach.Contracts.Enums;

namespace TradingCoach.Contracts.Notifications;

public sealed record NotificationResponse(
    Guid Id, NotificationType Type, NotificationSeverity Severity, string Title, string Message,
    string? ActionUrl, bool IsRead, DateTimeOffset? ReadAt, Guid? RelatedWeeklyReviewId,
    Guid? RelatedWeeklyAiAnalysisId, Guid? RelatedAutomationRunId, DateTimeOffset CreatedAt);

public sealed record UnreadNotificationCountResponse(int Count);
public sealed record MarkAllNotificationsReadResponse(int UpdatedCount);
