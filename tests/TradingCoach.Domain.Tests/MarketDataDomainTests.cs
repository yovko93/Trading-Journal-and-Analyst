using FluentAssertions;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Tests;

public sealed class MarketDataDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void MarketBarPreservesContractIdentityAndDecimalValues()
    {
        var bar = new MarketBar(Guid.NewGuid(), Guid.NewGuid(), MarketTimeframe.OneMinute,
            Now, Now.AddMinutes(1), 25_000.25m, 25_001m, 25_000m, 25_000.75m, 123m,
            "Databento", "GLBX.MDP3", 42, MarketDataQualityStatus.Valid, Guid.NewGuid(), Now, Now);
        bar.Open.Should().Be(25_000.25m); bar.FuturesContractId.Should().NotBeEmpty(); bar.Volume.Should().Be(123m);
    }

    [Fact]
    public void MarketBarRejectsInvalidBoundary()
    {
        var action = () => new MarketBar(Guid.NewGuid(), Guid.NewGuid(), MarketTimeframe.OneMinute,
            Now, Now, 1m, 1m, 1m, 1m, 0m, "Test", "Test", null,
            MarketDataQualityStatus.Valid, Guid.NewGuid(), Now, Now);
        action.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void ContractRollDistinguishesAnalyticalEffectiveTimeFromExpiration()
    {
        var roll = new FuturesContractRoll(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            FuturesRollRule.Volume, Now, "Synthetic", "Volume crossover", Now);
        roll.EffectiveAt.Should().Be(Now); roll.RollRule.Should().Be(FuturesRollRule.Volume);
    }

    [Fact]
    public void ContractRollCannotPointToSameContract()
    {
        var contract = Guid.NewGuid();
        var action = () => new FuturesContractRoll(Guid.NewGuid(), contract, contract, FuturesRollRule.Calendar,
            Now, "Test", null, Now);
        action.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void MarketDataJobUsesBoundedLeaseAndRetryStates()
    {
        var job = new MarketDataJob(MarketDataJobType.HistoricalBackfill, "{}", Guid.NewGuid(), Now, 3, Now);
        job.TryClaim("worker", Now, TimeSpan.FromMinutes(1)).Should().BeTrue();
        job.AttemptCount.Should().Be(1); job.Status.Should().Be(MarketDataJobStatus.Running);
        job.ScheduleRetry("TEMP", "Temporary failure.", Now.AddMinutes(1), Now);
        job.Status.Should().Be(MarketDataJobStatus.Pending);
    }

    [Fact]
    public void GapResolvesOnlyAfterExplicitRepairLifecycle()
    {
        var gap = new MarketDataGap(Guid.NewGuid(), MarketTimeframe.OneMinute,
            Now, Now.AddMinutes(2), 2, Now);
        gap.BeginRepair(); gap.Status.Should().Be(MarketDataGapStatus.Repairing);
        gap.Resolve(Now.AddMinutes(3)); gap.Status.Should().Be(MarketDataGapStatus.Resolved);
    }
}
