using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class WeeklyAutomationCompletionService(
    ITradingCoachDbContext dbContext,
    INotificationOrchestrator notifications,
    IClock clock) : IWeeklyAutomationCompletionService
{
    public async Task AiCompletedAsync(Guid analysisId, CancellationToken cancellationToken)
    {
        var run = await dbContext.FindWeeklyAutomationRunByAnalysisAsync(analysisId, cancellationToken);
        if (run is null || run.Status != WeeklyAutomationRunStatus.GeneratingAi) return;
        run.Complete(clock.UtcNow);
        var preference = await dbContext.FindWeeklyReviewAutomationSettingsAsync(run.UserId, true, cancellationToken);
        preference?.RecordSuccess(clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (preference is null || (!preference.SendInAppNotification && !preference.SendEmailNotification)) return;
        await notifications.CreateAsync(new(run.UserId, NotificationType.WeeklyAiReviewReady,
            NotificationSeverity.Success, "AI weekly review ready",
            $"Your AI trading review for {WeeklyNotificationTemplates.Period(run.WeekStartDate, run.WeekEndDate)} is ready.",
            $"/weekly-reviews/{run.WeeklyReviewId:D}?accountId={run.TradingAccountId:D}", run.WeeklyReviewId,
            analysisId, run.Id, preference.SendEmailNotification), cancellationToken);
    }

    public async Task AiFailedAsync(Guid analysisId, string errorCode, string safeReason,
        CancellationToken cancellationToken)
    {
        var run = await dbContext.FindWeeklyAutomationRunByAnalysisAsync(analysisId, cancellationToken);
        if (run is null || run.Status != WeeklyAutomationRunStatus.GeneratingAi) return;
        run.CompleteWithoutAi(errorCode, safeReason, clock.UtcNow);
        var preference = await dbContext.FindWeeklyReviewAutomationSettingsAsync(run.UserId, true, cancellationToken);
        preference?.RecordFailure(clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (preference is null || (!preference.SendInAppNotification && !preference.SendEmailNotification)) return;
        await notifications.CreateAsync(new(run.UserId, NotificationType.WeeklyAutomationPartialFailure,
            NotificationSeverity.Warning, "Weekly statistics ready",
            "Your statistics were generated, but AI analysis could not be completed.",
            $"/weekly-reviews/{run.WeeklyReviewId:D}?accountId={run.TradingAccountId:D}", run.WeeklyReviewId,
            analysisId, run.Id, preference.SendEmailNotification), cancellationToken);
    }
}
