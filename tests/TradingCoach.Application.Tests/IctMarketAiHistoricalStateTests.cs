using FluentAssertions;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class IctMarketAiHistoricalStateTests
{
    private static readonly DateTimeOffset Base = new(2026, 8, 20, 13, 30, 0, TimeSpan.Zero);

    [Fact]
    public void ConfirmationThatOccurredLaterIsReconstructedAsDetected()
    {
        var feature = Feature(Base, Base.AddMinutes(10), IctFeatureState.Confirmed, "{}");

        IctMarketAiInputService.FeatureStateAt(feature, Base.AddMinutes(5))
            .Should().Be(IctFeatureState.Detected);
        IctMarketAiInputService.FeatureStateAt(feature, Base.AddMinutes(10))
            .Should().Be(IctFeatureState.Confirmed);
    }

    [Fact]
    public void LaterMitigationAndInvalidationDoNotLeakIntoEarlierState()
    {
        var mitigated = Feature(Base, Base, IctFeatureState.Mitigated,
            "{\"touchedAtUtc\":\"2026-08-20T14:15:00Z\"}");
        var invalidated = Feature(Base, Base, IctFeatureState.Confirmed, "{}");
        invalidated.Transition(IctFeatureState.Invalidated, Base.AddMinutes(45), "{}");

        IctMarketAiInputService.FeatureStateAt(mitigated, Base.AddMinutes(30))
            .Should().Be(IctFeatureState.Confirmed);
        IctMarketAiInputService.FeatureStateAt(mitigated, Base.AddMinutes(45))
            .Should().Be(IctFeatureState.Mitigated);
        IctMarketAiInputService.FeatureStateAt(invalidated, Base.AddMinutes(30))
            .Should().Be(IctFeatureState.Confirmed);
        IctMarketAiInputService.FeatureStateAt(invalidated, Base.AddMinutes(45))
            .Should().Be(IctFeatureState.Invalidated);
    }

    [Fact]
    public void ScenarioLifecycleIsReconstructedWithoutUsingFutureOutcomeEarly()
    {
        var scenario = new IctScenario(Guid.NewGuid(), "NQ", Base.AddMinutes(15),
            IctScenarioType.BullishReversal, IctDirection.Bullish, 11, 23_400m, 23_405m,
            23_390m, IctScenarioState.Eligible, "ict-v1", "SWEEP_MSS_FVG",
            "CLOSE_BELOW_STRUCTURAL_LOW", null, Base.AddMinutes(15));
        scenario.Transition(IctScenarioState.Completed);
        var outcome = new IctScenarioOutcome(scenario.Id, Base.AddMinutes(16),
            Base.AddMinutes(45), null, 50m, 5m, IctScenarioOutcomeStatus.TargetReached,
            Base.AddMinutes(45));

        IctMarketAiInputService.ScenarioStateAt(scenario, Base.AddMinutes(15), outcome)
            .Should().Be(IctScenarioState.Eligible);
        IctMarketAiInputService.ScenarioStateAt(scenario, Base.AddMinutes(20), outcome)
            .Should().Be(IctScenarioState.Triggered);
        IctMarketAiInputService.ScenarioStateAt(scenario, Base.AddMinutes(46), outcome)
            .Should().Be(IctScenarioState.Completed);
    }

    private static IctFeature Feature(DateTimeOffset detected, DateTimeOffset? confirmed,
        IctFeatureState state, string evidenceJson) => new(Guid.NewGuid(), "NQ", "NQU6",
        IctFeatureType.MarketStructureShift, MarketTimeframe.FiveMinutes,
        IctDirection.Bullish, detected, confirmed, 23_400m, null, null, state, 1m,
        "MSS", "ict-v1", evidenceJson, detected);
}
