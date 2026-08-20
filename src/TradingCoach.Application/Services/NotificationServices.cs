using System.Globalization;
using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class NotificationService(
    ITradingCoachDbContext dbContext, ICurrentUser currentUser, IClock clock) : INotificationService
{
    public async Task<PagedResult<NotificationModel>> ListAsync(NotificationQuery query,
        CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page); var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var (items, count) = await dbContext.ListUserNotificationsAsync(UserId(), page, pageSize,
            query.IsRead, query.Type, query.From, query.To, cancellationToken);
        return new(items.Select(Map).ToArray(), page, pageSize, count);
    }

    public Task<int> GetUnreadCountAsync(CancellationToken cancellationToken) =>
        dbContext.CountUnreadNotificationsAsync(UserId(), cancellationToken);

    public async Task<NotificationModel?> MarkReadAsync(Guid notificationId,
        CancellationToken cancellationToken)
    {
        var value = await dbContext.FindUserNotificationAsync(notificationId, UserId(), true, cancellationToken);
        if (value is null) return null;
        value.MarkRead(clock.UtcNow); await dbContext.SaveChangesAsync(cancellationToken); return Map(value);
    }

    public async Task<int> MarkAllReadAsync(CancellationToken cancellationToken)
    {
        var values = await dbContext.ListUnreadNotificationsAsync(UserId(), cancellationToken);
        foreach (var value in values) value.MarkRead(clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken); return values.Count;
    }

    private Guid UserId() => currentUser.IsAuthenticated ? currentUser.UserId : throw new UnauthenticatedUserException();
    internal static NotificationModel Map(UserNotification value) => new(value.Id, value.Type, value.Severity,
        value.Title, value.Message, value.ActionUrl, value.IsRead, value.ReadAt, value.RelatedWeeklyReviewId,
        value.RelatedWeeklyAiAnalysisId, value.RelatedAutomationRunId, value.CreatedAt);
}

internal sealed partial class NotificationOrchestrator(
    ITradingCoachDbContext dbContext, AutomationRuntimeSettings settings, IClock clock,
    Microsoft.Extensions.Logging.ILogger<NotificationOrchestrator> logger) : INotificationOrchestrator
{
    public async Task<UserNotification?> CreateAsync(CreateNotificationCommand command,
        CancellationToken cancellationToken)
    {
        if (await dbContext.UserNotificationExistsAsync(command.UserId, command.Type,
                command.AutomationRunId, cancellationToken)) return null;
        var now = clock.UtcNow;
        var notification = new UserNotification(command.UserId, command.Type, command.Severity,
            command.Title, command.Message, command.ActionUrl, command.WeeklyReviewId,
            command.AiAnalysisId, command.AutomationRunId, now);
        var inApp = new NotificationDelivery(notification.Id, NotificationChannel.InApp, 1, now, delivered: true);
        notification.AddDelivery(inApp);
        dbContext.AddUserNotification(notification); dbContext.AddNotificationDelivery(inApp);
        if (command.SendEmail)
        {
            var email = new NotificationDelivery(notification.Id, NotificationChannel.Email,
                settings.NotificationMaxAttempts, now);
            notification.AddDelivery(email); dbContext.AddNotificationDelivery(email);
            var payload = JsonSerializer.Serialize(new DispatchNotificationJobPayload(email.Id));
            dbContext.AddScheduledJob(new(command.UserId, ScheduledJobType.DispatchNotification,
                ScheduleKey.Create("notification-email", email.Id), now, payload,
                settings.NotificationMaxAttempts, now));
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        LogNotificationCreated(logger, notification.Id, command.UserId, command.Type,
            command.AutomationRunId, command.SendEmail);
        return notification;
    }

    [Microsoft.Extensions.Logging.LoggerMessage(1, Microsoft.Extensions.Logging.LogLevel.Information,
        "Created notification {NotificationId} for user {UserId}, type {NotificationType}, automation run {AutomationRunId}; email requested: {EmailRequested}.")]
    private static partial void LogNotificationCreated(Microsoft.Extensions.Logging.ILogger logger,
        Guid notificationId, Guid userId, NotificationType notificationType,
        Guid? automationRunId, bool emailRequested);
}

internal sealed class NotificationDeliveryService(IEmailNotificationProvider emailProvider)
    : INotificationDeliveryService
{
    public async Task DeliverAsync(NotificationDeliveryRequest request, CancellationToken cancellationToken) =>
        _ = await emailProvider.SendAsync(request, cancellationToken);
}

internal static class WeeklyNotificationTemplates
{
    public static string Period(DateOnly start, DateOnly end) =>
        $"{start.ToString("MMM d", CultureInfo.InvariantCulture)}–{end.ToString("MMM d", CultureInfo.InvariantCulture)}";
}
