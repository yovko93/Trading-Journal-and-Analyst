using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Application.Services;

public interface IWeeklyScheduleCalculator
{
    WeeklyScheduleOccurrence GetNextOccurrence(WeeklyReviewAutomationSettings settings, DateTimeOffset from);
    WeeklyScheduleOccurrence GetMostRecentOccurrence(WeeklyReviewAutomationSettings settings, DateTimeOffset atOrBefore);
}

public interface IWeeklyAutomationScheduler
{
    Task<int> ScheduleDueRunsAsync(DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IScheduledJobProcessor
{
    Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken);
}

public interface IWeeklyAutomationService
{
    Task<WeeklyAutomationSettingsModel> GetSettingsAsync(CancellationToken cancellationToken);
    Task<WeeklyAutomationSettingsModel> UpdateSettingsAsync(UpdateWeeklyAutomationSettingsCommand command,
        CancellationToken cancellationToken);
    Task<WeeklyScheduleOccurrence> GetNextRunAsync(CancellationToken cancellationToken);
    Task<PagedResult<WeeklyAutomationRunModel>> GetHistoryAsync(int page, int pageSize,
        CancellationToken cancellationToken);
    Task<WeeklyAutomationRunModel?> GetRunAsync(Guid runId, CancellationToken cancellationToken);
    Task<WeeklyAutomationRunModel?> RetryAsync(Guid runId, CancellationToken cancellationToken);
}

public interface IWeeklyAutomationCompletionService
{
    Task AiCompletedAsync(Guid analysisId, CancellationToken cancellationToken);
    Task AiFailedAsync(Guid analysisId, string errorCode, string safeReason,
        CancellationToken cancellationToken);
}

public interface INotificationService
{
    Task<PagedResult<NotificationModel>> ListAsync(NotificationQuery query, CancellationToken cancellationToken);
    Task<int> GetUnreadCountAsync(CancellationToken cancellationToken);
    Task<NotificationModel?> MarkReadAsync(Guid notificationId, CancellationToken cancellationToken);
    Task<int> MarkAllReadAsync(CancellationToken cancellationToken);
}

public interface INotificationOrchestrator
{
    Task<UserNotification?> CreateAsync(CreateNotificationCommand command,
        CancellationToken cancellationToken);
}

public interface INotificationDeliveryService
{
    Task DeliverAsync(NotificationDeliveryRequest request, CancellationToken cancellationToken);
}

public interface IEmailNotificationProvider
{
    Task<NotificationProviderResult> SendAsync(NotificationDeliveryRequest request,
        CancellationToken cancellationToken);
}

public interface IAiOperationsTelemetryService
{
    Task<AiUsageTelemetryModel> GetAsync(AiUsageQuery query, CancellationToken cancellationToken);
}
