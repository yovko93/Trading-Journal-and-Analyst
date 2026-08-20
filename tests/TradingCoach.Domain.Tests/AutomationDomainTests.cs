using FluentAssertions;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Tests;

public sealed class AutomationDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AutomationDefaultsAreSafeAndDisabled()
    {
        var settings = new WeeklyReviewAutomationSettings(Guid.NewGuid(), Now);

        settings.IsEnabled.Should().BeFalse();
        settings.TimeZoneId.Should().Be("America/New_York");
        settings.RunDay.Should().Be(DayOfWeek.Monday);
        settings.RunTimeLocal.Should().Be(new TimeOnly(8, 0));
        settings.SendInAppNotification.Should().BeTrue();
        settings.SendEmailNotification.Should().BeFalse();
    }

    [Fact]
    public void PendingScheduledJobCanBeClaimedAndCompleted()
    {
        var job = Job();

        job.TryClaim("worker-a", Now, TimeSpan.FromMinutes(2)).Should().BeTrue();
        job.Complete(Now.AddSeconds(10));

        job.Status.Should().Be(ScheduledJobStatus.Completed);
        job.AttemptCount.Should().Be(1);
        job.LeaseOwner.Should().BeNull();
    }

    [Fact]
    public void ValidJobLeaseCannotBeStolenButExpiredLeaseCanBeReclaimed()
    {
        var job = Job();
        job.TryClaim("worker-a", Now, TimeSpan.FromMinutes(2)).Should().BeTrue();

        job.TryClaim("worker-b", Now.AddMinutes(1), TimeSpan.FromMinutes(2)).Should().BeFalse();
        job.TryClaim("worker-b", Now.AddMinutes(3), TimeSpan.FromMinutes(2)).Should().BeTrue();

        job.LeaseOwner.Should().Be("worker-b");
        job.AttemptCount.Should().Be(2);
    }

    [Fact]
    public void TransientFailureSchedulesBoundedRetry()
    {
        var job = Job();
        job.TryClaim("worker-a", Now, TimeSpan.FromMinutes(2));

        job.ScheduleRetry("TEMPORARY", "Try again later.", Now.AddMinutes(1), Now);

        job.Status.Should().Be(ScheduledJobStatus.Pending);
        job.NextAttemptAt.Should().Be(Now.AddMinutes(1));
        job.LeaseOwner.Should().BeNull();
    }

    [Fact]
    public void MaximumAttemptsEndInPermanentFailure()
    {
        var job = Job(maxAttempts: 1);
        job.TryClaim("worker-a", Now, TimeSpan.FromMinutes(2));

        job.ScheduleRetry("TEMPORARY", "Try again later.", Now.AddMinutes(1), Now);

        job.Status.Should().Be(ScheduledJobStatus.Failed);
        job.NextAttemptAt.Should().BeNull();
    }

    [Fact]
    public void CompletedScheduledJobCannotRunAgain()
    {
        var job = Job();
        job.TryClaim("worker-a", Now, TimeSpan.FromMinutes(2));
        job.Complete(Now);

        job.TryClaim("worker-b", Now.AddMinutes(3), TimeSpan.FromMinutes(2)).Should().BeFalse();
    }

    [Fact]
    public void DeliveryAttemptsMustBeBounded()
    {
        var action = () => new NotificationDelivery(Guid.NewGuid(), NotificationChannel.Email, 0, Now);

        action.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void InAppDeliveryCanBePersistedAsAlreadySent()
    {
        var delivery = new NotificationDelivery(Guid.NewGuid(), NotificationChannel.InApp, 1, Now, true);

        delivery.Status.Should().Be(NotificationDeliveryStatus.Sent);
        delivery.SentAt.Should().Be(Now);
    }

    [Fact]
    public void PartiallyCompletedAutomationResetsOnlyIncompleteStage()
    {
        var run = new WeeklyAutomationRun(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 8, 10),
            "America/New_York", true, true, Now, Now);
        run.StartStatistics(Now); run.CompleteStatistics(Guid.NewGuid(), Now);
        run.CompleteWithoutAi("AI_DISABLED", "AI is disabled.", Now);

        run.ResetIncompleteStage(Now.AddMinutes(1));

        run.Status.Should().Be(WeeklyAutomationRunStatus.StatisticsCompleted);
        run.StatisticsCompleted.Should().BeTrue();
        run.CompletedAt.Should().BeNull();
    }

    private static ScheduledJob Job(int maxAttempts = 3) => new(Guid.NewGuid(),
        ScheduledJobType.GenerateWeeklyReview, new string('a', 64), Now, "{}", maxAttempts, Now);
}
