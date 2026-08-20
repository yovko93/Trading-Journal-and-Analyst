using FluentAssertions;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Tests;

public sealed class AgentRunTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void PendingRunCanBeClaimedWithBoundedLease()
    {
        var run = Create();

        run.TryClaim("worker-a", Now, TimeSpan.FromMinutes(2)).Should().BeTrue();

        run.Status.Should().Be(AgentRunStatus.Running);
        run.AttemptCount.Should().Be(1);
        run.LeaseOwner.Should().Be("worker-a");
        run.LeaseExpiresAt.Should().Be(Now.AddMinutes(2));
        run.ClientRequestId.Should().Be($"{run.Id:D}-1");
    }

    [Fact]
    public void ValidLeaseCannotBeStolenButExpiredLeaseCanBeReclaimed()
    {
        var run = Create();
        run.TryClaim("worker-a", Now, TimeSpan.FromMinutes(2)).Should().BeTrue();

        run.TryClaim("worker-b", Now.AddMinutes(1), TimeSpan.FromMinutes(2)).Should().BeFalse();
        run.TryClaim("worker-b", Now.AddMinutes(3), TimeSpan.FromMinutes(2)).Should().BeTrue();

        run.LeaseOwner.Should().Be("worker-b");
        run.AttemptCount.Should().Be(2);
    }

    [Fact]
    public void TransientFailureSchedulesRetryAndReleasesLease()
    {
        var run = Create();
        run.TryClaim("worker-a", Now, TimeSpan.FromMinutes(2));

        run.ScheduleRetry(AiProviderFailureCategory.RateLimited, "OPENAI_RATE_LIMITED", "Try later.",
            Now.AddSeconds(8), "request-1", Now);

        run.Status.Should().Be(AgentRunStatus.Pending);
        run.NextAttemptAt.Should().Be(Now.AddSeconds(8));
        run.IsTransientFailure.Should().BeTrue();
        run.LeaseOwner.Should().BeNull();
    }

    [Fact]
    public void MaximumAttemptsConvertTransientFailureToTerminalFailure()
    {
        var run = Create(maxAttempts: 1);
        run.TryClaim("worker-a", Now, TimeSpan.FromMinutes(2));

        run.ScheduleRetry(AiProviderFailureCategory.ProviderUnavailable, "OPENAI_DOWN", "Unavailable.",
            Now.AddSeconds(5), null, Now);

        run.Status.Should().Be(AgentRunStatus.Failed);
        run.NextAttemptAt.Should().BeNull();
    }

    [Fact]
    public void CompletedRunCannotBeClaimedOrCompletedAgain()
    {
        var run = Create();
        run.TryClaim("worker-a", Now, TimeSpan.FromMinutes(2));
        run.Complete("gpt-test", "response-1", "request-1", 100, 50, 10, 5, 0.01m, "test", Now);

        run.TryClaim("worker-b", Now.AddMinutes(3), TimeSpan.FromMinutes(2)).Should().BeFalse();
        var act = () => run.Complete("gpt-test", null, null, 0, 0, 0, 0, null, null, Now);
        act.Should().Throw<DomainValidationException>();
    }

    private static AgentRun Create(int maxAttempts = 3) => new(
        "OpenAI", "gpt-test", "weekly-review-v1", "weekly-review-output-v1",
        new string('a', 64), new string('b', 64), maxAttempts, Now);
}
