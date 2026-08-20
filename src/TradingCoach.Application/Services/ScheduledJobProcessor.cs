using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

internal sealed partial class ScheduledJobProcessor(
    ITradingCoachDbContext dbContext,
    IWeeklyReviewService reviewService,
    IWeeklyReviewAiService aiService,
    INotificationDeliveryService deliveryService,
    INotificationOrchestrator notifications,
    AutomationRuntimeSettings runtimeSettings,
    WeeklyReviewAiRuntimeSettings aiSettings,
    IClock clock,
    Microsoft.Extensions.Logging.ILogger<ScheduledJobProcessor> logger) : IScheduledJobProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken)
    {
        if (!runtimeSettings.Enabled) return false;
        var job = await dbContext.ClaimNextScheduledJobAsync(
            workerId, clock.UtcNow, runtimeSettings.JobLeaseDuration, cancellationToken);
        if (job is null) return false;
        LogJobClaimed(logger, job.Id, job.JobType, job.UserId, workerId, job.AttemptCount);
        try
        {
            switch (job.JobType)
            {
                case ScheduledJobType.GenerateWeeklyReview:
                    await ProcessWeeklyAsync(job, cancellationToken);
                    break;
                case ScheduledJobType.DispatchNotification:
                    await ProcessNotificationAsync(job, cancellationToken);
                    break;
                default:
                    throw new DomainValidationException("The scheduled job type is unsupported.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogJobProcessingFailed(logger, exception, job.Id, job.JobType, job.UserId);
            await HandleFailureAsync(job, exception, cancellationToken);
        }
        LogJobFinished(logger, job.Id, job.Status, job.AttemptCount);
        return true;
    }

    private async Task ProcessWeeklyAsync(ScheduledJob job, CancellationToken cancellationToken)
    {
        var payload = Deserialize<GenerateWeeklyReviewJobPayload>(job.PayloadJson);
        var run = await dbContext.FindWeeklyAutomationRunForProcessingAsync(
            payload.AutomationRunId, cancellationToken)
            ?? throw new DomainValidationException("The scheduled automation run no longer exists.");
        var preference = await dbContext.FindWeeklyReviewAutomationSettingsAsync(
            run.UserId, true, cancellationToken)
            ?? throw new DomainValidationException("Weekly automation settings no longer exist.");
        if (run.Status is WeeklyAutomationRunStatus.Completed or WeeklyAutomationRunStatus.CompletedWithoutAi)
        {
            job.Complete(clock.UtcNow); await dbContext.SaveChangesAsync(cancellationToken); return;
        }

        WeeklyReviewDetailsModel review;
        if (!run.StatisticsCompleted)
        {
            run.StartStatistics(clock.UtcNow); await dbContext.SaveChangesAsync(cancellationToken);
            var result = await reviewService.GenerateForUserAsync(run.UserId,
                new(run.TradingAccountId, run.WeekStartDate, run.TimeZoneId, ForceRecalculate: false),
                cancellationToken);
            review = result.Review;
            run.CompleteStatistics(review.Summary.Id, clock.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        else
        {
            review = await reviewService.GetForUserAsync(run.UserId, run.TradingAccountId,
                run.WeeklyReviewId!.Value, cancellationToken)
                ?? throw new DomainValidationException("The generated weekly review no longer exists.");
        }

        if (review.Summary.TradeCount == 0)
        {
            run.CompleteWithoutAi("NO_ELIGIBLE_TRADES", "No closed trades were recorded for the completed week.", clock.UtcNow);
            preference.RecordSuccess(clock.UtcNow);
            job.Complete(clock.UtcNow); await dbContext.SaveChangesAsync(cancellationToken);
            await NotifyPartialAsync(run, preference, "Weekly review ready",
                $"No closed trades were recorded for {WeeklyNotificationTemplates.Period(run.WeekStartDate, run.WeekEndDate)}.",
                NotificationType.WeeklyReviewReady, NotificationSeverity.Informational, cancellationToken);
            return;
        }

        if (!run.AiRequested)
        {
            run.CompleteWithoutAi("AI_NOT_REQUESTED", "AI interpretation was not requested.", clock.UtcNow);
            preference.RecordSuccess(clock.UtcNow); job.Complete(clock.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            await NotifyPartialAsync(run, preference, "Weekly review ready",
                $"Your review for {WeeklyNotificationTemplates.Period(run.WeekStartDate, run.WeekEndDate)} is ready: {review.Summary.TradeCount} trades, {review.Summary.NetProfitLoss:+0.##;-0.##;0} {review.Summary.Currency} net P&L.",
                NotificationType.WeeklyReviewReady, NotificationSeverity.Success, cancellationToken);
            return;
        }

        var skip = await AiSkipReasonAsync(run, preference, cancellationToken);
        if (skip is not null)
        {
            run.CompleteWithoutAi(skip.Value.Code, skip.Value.Reason, clock.UtcNow);
            preference.RecordFailure(clock.UtcNow); job.Complete(clock.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            await NotifyPartialAsync(run, preference, "Weekly statistics ready",
                $"Your statistics were generated, but AI analysis was skipped. {skip.Value.Reason}",
                NotificationType.WeeklyAutomationPartialFailure, NotificationSeverity.Warning, cancellationToken);
            return;
        }

        var queued = await aiService.QueueForUserAsync(run.UserId,
            new(run.TradingAccountId, review.Summary.Id,
                new(preference.IncludeTradeNotes, preference.IncludeJournalExcerpts,
                    preference.IncludeSetupDescriptions, preference.IncludeMistakeNotes,
                    preference.AiOutputLanguage), ForceNewAnalysis: false), cancellationToken);
        run.StartAi(queued.Analysis.Id, clock.UtcNow);
        if (queued.Analysis.Status is WeeklyReviewAiAnalysisStatus.Completed or WeeklyReviewAiAnalysisStatus.Superseded)
        {
            run.Complete(clock.UtcNow); preference.RecordSuccess(clock.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            await NotifyAiCompleteAsync(run, preference, cancellationToken);
        }
        job.Complete(clock.UtcNow); await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task ProcessNotificationAsync(ScheduledJob job, CancellationToken cancellationToken)
    {
        var payload = Deserialize<DispatchNotificationJobPayload>(job.PayloadJson);
        var delivery = await dbContext.FindNotificationDeliveryAsync(
            payload.NotificationDeliveryId, true, cancellationToken)
            ?? throw new DomainValidationException("The notification delivery no longer exists.");
        if (delivery.Status is NotificationDeliveryStatus.Sent or NotificationDeliveryStatus.Disabled)
        {
            job.Complete(clock.UtcNow); await dbContext.SaveChangesAsync(cancellationToken); return;
        }
        if (!runtimeSettings.EmailEnabled)
        {
            delivery.Disable("Email delivery is disabled by server configuration.", clock.UtcNow);
            job.Complete(clock.UtcNow); await dbContext.SaveChangesAsync(cancellationToken); return;
        }
        var notification = delivery.UserNotification!;
        var recipient = await dbContext.FindUserEmailAsync(notification.UserId, cancellationToken);
        if (string.IsNullOrWhiteSpace(recipient))
            throw new NotificationDeliveryException(NotificationFailureCategory.Permanent,
                "EMAIL_RECIPIENT_UNAVAILABLE", "The notification recipient is unavailable.", false);
        delivery.BeginAttempt(clock.UtcNow); await dbContext.SaveChangesAsync(cancellationToken);
        await deliveryService.DeliverAsync(new(notification.Id, notification.UserId, recipient,
            notification.Type, notification.Title, notification.Message), cancellationToken);
        delivery.Sent(null, clock.UtcNow); job.Complete(clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<(string Code, string Reason)?> AiSkipReasonAsync(WeeklyAutomationRun run,
        WeeklyReviewAutomationSettings preference, CancellationToken cancellationToken)
    {
        if (!aiSettings.Enabled) return ("AI_PROVIDER_DISABLED", "The AI provider is disabled.");
        var (dayStart, dayEnd) = LocalDayBounds(clock.UtcNow, preference.TimeZoneId);
        if (await dbContext.CountAutomaticAiAnalysesAsync(run.UserId, dayStart, dayEnd, cancellationToken)
            >= preference.MaxAutomaticAiAnalysesPerDay)
            return ("AI_DAILY_LIMIT_REACHED", "The automatic daily AI analysis limit was reached.");
        if (!preference.MonthlyAiBudgetEnabled || preference.MonthlyAiBudgetUsd is null) return null;
        if (!aiSettings.Pricing.TryGetValue(aiSettings.Model, out var pricing)
            || pricing.InputPerMillionUsd is null || pricing.OutputPerMillionUsd is null)
            return null; // Monetary enforcement is intentionally disabled without approved pricing.
        var (monthStart, monthEnd) = LocalMonthBounds(clock.UtcNow, preference.TimeZoneId);
        var costs = await dbContext.GetAiCostTotalsAsync(run.UserId, monthStart, monthEnd, cancellationToken);
        if (costs.CostedCount != costs.CompletedCount) return null;
        return costs.KnownCost >= preference.MonthlyAiBudgetUsd.Value
            ? ("AI_MONTHLY_BUDGET_REACHED", "The configured monthly AI budget was reached.") : null;
    }

    private async Task HandleFailureAsync(ScheduledJob job, Exception exception,
        CancellationToken cancellationToken)
    {
        var transient = exception is NotificationDeliveryException notificationFailure
            ? notificationFailure.IsTransient
            : exception is TimeoutException or HttpRequestException;
        var code = exception is NotificationDeliveryException deliveryFailure
            ? deliveryFailure.ErrorCode : exception is DomainValidationException ? "SCHEDULED_JOB_INVALID" : "SCHEDULED_JOB_FAILED";
        var reason = exception is NotificationDeliveryException safe ? safe.Message : "The scheduled job could not be completed safely.";
        if (job.JobType == ScheduledJobType.DispatchNotification)
        {
            var payload = Deserialize<DispatchNotificationJobPayload>(job.PayloadJson);
            var delivery = await dbContext.FindNotificationDeliveryAsync(payload.NotificationDeliveryId, true, cancellationToken);
            if (delivery is not null)
            {
                if (transient && job.AttemptCount < job.MaxAttempts)
                    delivery.Retry(code, reason, clock.UtcNow.Add(Backoff(job)));
                else delivery.Fail(code, reason, clock.UtcNow);
            }
        }
        if (transient && job.AttemptCount < job.MaxAttempts)
            job.ScheduleRetry(code, reason, clock.UtcNow.Add(Backoff(job)), clock.UtcNow);
        else job.Fail(code, reason, clock.UtcNow);

        if (job.JobType == ScheduledJobType.GenerateWeeklyReview)
        {
            var payload = Deserialize<GenerateWeeklyReviewJobPayload>(job.PayloadJson);
            var run = await dbContext.FindWeeklyAutomationRunForProcessingAsync(payload.AutomationRunId, cancellationToken);
            if (run is not null)
            {
                run.Fail(code, reason, clock.UtcNow);
                var preference = await dbContext.FindWeeklyReviewAutomationSettingsAsync(run.UserId, true, cancellationToken);
                preference?.RecordFailure(clock.UtcNow);
                if (!transient || job.AttemptCount >= job.MaxAttempts)
                    await NotifyPartialAsync(run, preference, "Weekly automation failed",
                        "Your weekly review could not be generated.", NotificationType.WeeklyAutomationFailed,
                        NotificationSeverity.Error, cancellationToken);
            }
        }
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task NotifyPartialAsync(WeeklyAutomationRun run, WeeklyReviewAutomationSettings? preference,
        string title, string message, NotificationType type, NotificationSeverity severity,
        CancellationToken cancellationToken)
    {
        if (preference is null || (!preference.SendInAppNotification && !preference.SendEmailNotification)) return;
        await notifications.CreateAsync(new(run.UserId, type, severity, title, message,
            run.WeeklyReviewId is null ? null :
                $"/weekly-reviews/{run.WeeklyReviewId:D}?accountId={run.TradingAccountId:D}",
            run.WeeklyReviewId, run.WeeklyReviewAiAnalysisId, run.Id, preference.SendEmailNotification), cancellationToken);
    }

    private Task NotifyAiCompleteAsync(WeeklyAutomationRun run, WeeklyReviewAutomationSettings preference,
        CancellationToken cancellationToken) => NotifyPartialAsync(run, preference, "AI weekly review ready",
        $"Your AI trading review for {WeeklyNotificationTemplates.Period(run.WeekStartDate, run.WeekEndDate)} is ready.",
        NotificationType.WeeklyAiReviewReady, NotificationSeverity.Success, cancellationToken);

    private static T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOptions)
        ?? throw new DomainValidationException("The scheduled job payload is invalid.");
    private static TimeSpan Backoff(ScheduledJob job) => TimeSpan.FromSeconds(
        Math.Min(600, 10 * (1 << Math.Min(6, Math.Max(0, job.AttemptCount - 1)))) + Math.Abs(job.Id.GetHashCode()) % 5);

    private static (DateTimeOffset Start, DateTimeOffset End) LocalDayBounds(DateTimeOffset now, string zoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        return (ToUtc(date, zone), ToUtc(date.AddDays(1), zone));
    }
    private static (DateTimeOffset Start, DateTimeOffset End) LocalMonthBounds(DateTimeOffset now, string zoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var start = new DateOnly(local.Year, local.Month, 1);
        return (ToUtc(start, zone), ToUtc(start.AddMonths(1), zone));
    }
    private static DateTimeOffset ToUtc(DateOnly date, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    [Microsoft.Extensions.Logging.LoggerMessage(1, Microsoft.Extensions.Logging.LogLevel.Information,
        "Claimed scheduled job {ScheduledJobId} of type {JobType} for user {UserId} with worker {WorkerId} on attempt {AttemptCount}.")]
    private static partial void LogJobClaimed(Microsoft.Extensions.Logging.ILogger logger,
        Guid scheduledJobId, ScheduledJobType jobType, Guid userId, string workerId, int attemptCount);
    [Microsoft.Extensions.Logging.LoggerMessage(2, Microsoft.Extensions.Logging.LogLevel.Error,
        "Scheduled job {ScheduledJobId} of type {JobType} for user {UserId} failed during processing; no sensitive payload was logged.")]
    private static partial void LogJobProcessingFailed(Microsoft.Extensions.Logging.ILogger logger,
        Exception exception, Guid scheduledJobId, ScheduledJobType jobType, Guid userId);
    [Microsoft.Extensions.Logging.LoggerMessage(3, Microsoft.Extensions.Logging.LogLevel.Information,
        "Scheduled job {ScheduledJobId} finished iteration with status {Status} after {AttemptCount} attempts.")]
    private static partial void LogJobFinished(Microsoft.Extensions.Logging.ILogger logger,
        Guid scheduledJobId, ScheduledJobStatus status, int attemptCount);
}
