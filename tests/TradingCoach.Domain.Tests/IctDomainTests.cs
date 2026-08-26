using FluentAssertions;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Tests;

public sealed class IctDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Hash = new('A', 64);

    [Fact]
    public void AnalysisRunSupportsDurableLeaseProgressAndCompletion()
    {
        var run = CreateRun();
        run.TryClaim("worker-1", Now, TimeSpan.FromMinutes(5)).Should().BeTrue();
        run.ReportProgress(50, 100);
        run.Complete(12, 1, Now.AddMinutes(1));

        run.Status.Should().Be(IctAnalysisRunStatus.CompletedWithWarnings);
        run.FeatureCount.Should().Be(12);
        run.LeaseOwner.Should().BeNull();
    }

    [Fact]
    public void ExpiredAnalysisLeaseCanBeReclaimedWithinAttemptLimit()
    {
        var run = CreateRun();
        run.TryClaim("worker-1", Now, TimeSpan.FromMinutes(1)).Should().BeTrue();
        run.TryClaim("worker-2", Now.AddMinutes(2), TimeSpan.FromMinutes(1)).Should().BeTrue();
        run.AttemptCount.Should().Be(2);
        run.LeaseOwner.Should().Be("worker-2");
    }

    [Fact]
    public void AnalysisHashMustBeSha256()
    {
        var action = () => new IctAnalysisRun("NQ", null, Now, Now.AddHours(1),
            MarketTimeframe.OneMinute, "ict-v1", "not-a-hash", Hash, Guid.NewGuid(), 3, Now);
        action.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void CompletedAnalysisCanBeMarkedStaleIdempotently()
    {
        var run = CreateRun();
        run.TryClaim("worker", Now, TimeSpan.FromMinutes(1));
        run.Complete(0, 0, Now.AddMinutes(1));
        run.MarkStale(Now.AddMinutes(2), "Canonical market bar revised.");
        run.MarkStale(Now.AddMinutes(3), "Ignored duplicate reason.");
        run.IsStale.Should().BeTrue();
        run.StaleReason.Should().Be("Canonical market bar revised.");
    }

    [Fact]
    public void FeatureRejectsInvertedPriceZone()
    {
        var action = () => new IctFeature(Guid.NewGuid(), "NQ", "NQU6",
            IctFeatureType.FairValueGap, MarketTimeframe.FiveMinutes, IctDirection.Bullish,
            Now, Now, 101m, 102m, 100m, IctFeatureState.Confirmed, 8m,
            "FVG", "FVG-v1", "{}", Now);
        action.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void ScenarioPreservesAuditableRuleIdentity()
    {
        var scenario = new IctScenario(Guid.NewGuid(), "nq", Now, IctScenarioType.BullishReversal,
            IctDirection.Bullish, 10, 100m, 101m, 98m, IctScenarioState.Eligible,
            "SCENARIO-v1", "SWEEP_MSS_FVG", "CLOSE_BELOW_STRUCTURAL_LOW", Guid.NewGuid(), Now);
        scenario.RootSymbol.Should().Be("NQ");
        scenario.ModelCode.Should().Be("SWEEP_MSS_FVG");
        scenario.InvalidationRuleCode.Should().Be("CLOSE_BELOW_STRUCTURAL_LOW");
    }

    private static IctAnalysisRun CreateRun() => new("NQ", null, Now, Now.AddHours(1),
        MarketTimeframe.OneMinute, "ict-v1", Hash, Hash, Guid.NewGuid(), 3, Now);
}
