using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed partial class WeeklyAutomationScheduler(
    ITradingCoachDbContext dbContext,
    IWeeklyScheduleCalculator calculator,
    AutomationRuntimeSettings settings,
    IClock clock,
    Microsoft.Extensions.Logging.ILogger<WeeklyAutomationScheduler> logger) : IWeeklyAutomationScheduler
{
    public async Task<int> ScheduleDueRunsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!settings.Enabled) return 0;
        var count = 0;
        var catchUpThreshold = now.ToUniversalTime().AddDays(-settings.SchedulerCatchUpDays);
        foreach (var preference in await dbContext.ListEnabledWeeklyReviewAutomationSettingsAsync(cancellationToken))
        {
            var scheduledForPreference = 0;
            var occurrence = calculator.GetMostRecentOccurrence(preference, now);
            if (occurrence.ScheduledForUtc < catchUpThreshold || occurrence.ScheduledForUtc > now) continue;
            foreach (var selection in preference.Accounts
                         .Where(value => value.IsEnabled && value.TradingAccount?.IsActive == true)
                         .OrderBy(value => value.TradingAccountId))
            {
                var key = ScheduleKey.Create(preference.UserId, selection.TradingAccountId,
                    preference.Id, occurrence.WeekStartDate, ScheduledJobType.GenerateWeeklyReview);
                if (await dbContext.ScheduledJobExistsAsync(key, cancellationToken)) continue;
                var run = new WeeklyAutomationRun(preference.UserId, selection.TradingAccountId,
                    occurrence.WeekStartDate, preference.TimeZoneId, preference.GenerateStatistics,
                    preference.GenerateAiAnalysis, occurrence.ScheduledForUtc, clock.UtcNow);
                var payload = JsonSerializer.Serialize(new GenerateWeeklyReviewJobPayload(run.Id));
                var job = new ScheduledJob(preference.UserId, ScheduledJobType.GenerateWeeklyReview,
                    key, occurrence.ScheduledForUtc, payload, settings.MaxJobAttempts, clock.UtcNow);
                if (await dbContext.TryAddWeeklyAutomationOccurrenceAsync(run, job, cancellationToken))
                {
                    count++;
                    scheduledForPreference++;
                    LogOccurrenceScheduled(logger, job.Id, run.Id, preference.UserId,
                        selection.TradingAccountId, occurrence.ScheduledForUtc);
                }
            }
            if (scheduledForPreference > 0)
            {
                preference.RecordScheduled(occurrence.ScheduledForUtc);
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }
        return count;
    }

    [Microsoft.Extensions.Logging.LoggerMessage(1, Microsoft.Extensions.Logging.LogLevel.Information,
        "Scheduled weekly job {ScheduledJobId} for automation run {AutomationRunId}, user {UserId}, account {TradingAccountId}, due {ScheduledFor}.")]
    private static partial void LogOccurrenceScheduled(Microsoft.Extensions.Logging.ILogger logger,
        Guid scheduledJobId, Guid automationRunId, Guid userId, Guid tradingAccountId,
        DateTimeOffset scheduledFor);
}
