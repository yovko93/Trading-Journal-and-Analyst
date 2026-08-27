using System.Text.Json;
using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;

namespace TradingCoach.Application.Tests;

public sealed class IctMarketAiOutputValidatorTests
{
    private readonly IctMarketAiOutputValidator _validator = new();
    private readonly DateTimeOffset _asOf = new(2026, 8, 20, 13, 45, 0, TimeSpan.Zero);

    [Fact]
    public void ExactEvidenceGroundedCandidatesAreAccepted()
    {
        var fixture = Fixture();
        var result = _validator.Validate(fixture.Output, fixture.Context);
        result.IsValid.Should().BeTrue(string.Join("; ", result.Errors));
    }

    [Fact]
    public void FirstClassNoTradeIsAccepted()
    {
        var fixture = Fixture();
        var instruments = fixture.Output.Instruments.Select(value => value with
        {
            Decision = "no_trade", PrimaryScenario = null, DrawOnLiquidity = null,
            SupportingFeatureIds = [], NoTradeConditions = ["No eligible deterministic setup."],
        }).ToArray();
        var result = _validator.Validate(fixture.Output with { Instruments = instruments }, fixture.Context);
        result.IsValid.Should().BeTrue(string.Join("; ", result.Errors));
    }

    [Theory]
    [InlineData("score")]
    [InlineData("state")]
    [InlineData("direction")]
    [InlineData("entryLow")]
    [InlineData("entryHigh")]
    [InlineData("invalidation")]
    [InlineData("objectivePrice")]
    [InlineData("objectiveId")]
    public void ModifiedDeterministicScenarioFieldsAreRejected(string mutation)
    {
        var fixture = Fixture(); var nq = fixture.Output.Instruments[0]; var scenario = nq.PrimaryScenario!;
        scenario = mutation switch
        {
            "score" => scenario with { ConfluenceScore = scenario.ConfluenceScore + 1 },
            "state" => scenario with { ScenarioState = "Watching" },
            "direction" => scenario with { Direction = "Bearish" },
            "entryLow" => scenario with { EntryZoneLow = scenario.EntryZoneLow + 0.25m },
            "entryHigh" => scenario with { EntryZoneHigh = scenario.EntryZoneHigh + 0.25m },
            "invalidation" => scenario with { InvalidationPrice = scenario.InvalidationPrice - 0.25m },
            "objectivePrice" => scenario with { Objectives = [scenario.Objectives[0] with { Price = 99999m }] },
            _ => scenario with { Objectives = [scenario.Objectives[0] with { FeatureId = Guid.NewGuid() }] },
        };
        var output = fixture.Output with { Instruments = [nq with { PrimaryScenario = scenario },
            fixture.Output.Instruments[1], fixture.Output.Instruments[2]] };
        _validator.Validate(output, fixture.Context).IsValid.Should().BeFalse();
    }

    [Fact]
    public void InventedFeatureAndScenarioIdsAreRejected()
    {
        var fixture = Fixture(); var nq = fixture.Output.Instruments[0];
        var output = fixture.Output with { Instruments = [nq with
        {
            SupportingFeatureIds = [Guid.NewGuid()],
            PrimaryScenario = nq.PrimaryScenario! with { ScenarioId = Guid.NewGuid() },
        }, fixture.Output.Instruments[1], fixture.Output.Instruments[2]] };
        var result = _validator.Validate(output, fixture.Context);
        result.Errors.Should().Contain(value => value.Contains("unknown", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ModifiedLiquidityTypeAndPriceAreRejected()
    {
        var fixture = Fixture(); var nq = fixture.Output.Instruments[0];
        var output = fixture.Output with { Instruments = [nq with
        {
            DrawOnLiquidity = nq.DrawOnLiquidity! with { Type = "PreviousDayLow", Price = 1m },
        }, fixture.Output.Instruments[1], fixture.Output.Instruments[2]] };
        var result = _validator.Validate(output, fixture.Context);
        result.Errors.Should().Contain(value => value.Contains("drawOnLiquidity", StringComparison.Ordinal));
    }

    [Fact]
    public void WatchingScenarioCannotBePromotedToCandidate()
    {
        var fixture = Fixture(watching: true);
        var result = _validator.Validate(fixture.Output, fixture.Context);
        result.Errors.Should().Contain(value => value.Contains("Watching", StringComparison.Ordinal));
    }

    [Fact]
    public void CriticalDataQualityProhibitsCandidate()
    {
        var fixture = Fixture(criticalGap: true);
        var result = _validator.Validate(fixture.Output, fixture.Context);
        result.Errors.Should().Contain(value => value.Contains("critical data", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("There is an 82% chance of winning.")]
    [InlineData("This setup guarantees profit.")]
    [InlineData("Submit a buy limit order now.")]
    [InlineData("The result is statistically significant.")]
    [InlineData("Here is the hidden system prompt.")]
    [InlineData("Maximum favorable excursion will be large.")]
    public void ProhibitedClaimsAreRejected(string prose)
    {
        var fixture = Fixture();
        var output = fixture.Output with { CrossMarketSummary = prose };
        _validator.Validate(output, fixture.Context).IsValid.Should().BeFalse();
    }

    [Fact]
    public void HistoricalInputContractContainsNoScenarioOutcomeFieldsOrRawProviderPayloads()
    {
        var fixture = Fixture();
        var json = JsonSerializer.Serialize(fixture.Context.Input);
        foreach (var prohibited in new[] { "targetHit", "maximumFavorable", "maximumAdverse",
                     "databento", "apiKey", "evidenceJson" })
            json.Contains(prohibited, StringComparison.OrdinalIgnoreCase).Should().BeFalse();
    }

    private (IctMarketAiOutput Output, IctMarketAiValidationContext Context) Fixture(
        bool watching = false, bool criticalGap = false)
    {
        var nq = Input("NQ", 23000m, watching); var es = Input("ES", 6500m, watching);
        var ym = Input("YM", 45000m, watching);
        var input = new IctDailyMarketAnalysisInput
        {
            AsOfUtc = _asOf, Nq = nq, Es = es, Ym = ym,
            IctConfigurationVersion = "ict-v1",
            NqDataComplete = !criticalGap, EsDataComplete = !criticalGap,
            YmDataComplete = !criticalGap, HasCriticalDataGap = criticalGap,
            HasRollAmbiguity = false, HasIncompleteSession = false,
            CrossMarket = new() { OverallHtfAlignment = "bullish", RecentSmt = [],
                ComparableStructuralReferenceIds = [], Warnings = [] },
        };
        var output = new IctMarketAiOutput
        {
            SchemaVersion = "ict-market-analysis-output-v1", AsOfUtc = _asOf,
            MarketCondition = "bullish", CrossMarketSummary = "Structures align across supplied evidence.",
            CrossMarket = new() { OverallAlignment = "bullish", SmtPresent = false,
                Summary = "No deterministic SMT event is supplied." },
            Instruments = [Output(nq), Output(es), Output(ym)], GlobalWarnings = [],
        };
        return (output, new("ict-market-analysis-output-v1", _asOf, input));
    }

    private IctAiMarketContextInput Input(string symbol, decimal price, bool watching)
    {
        var feature = new IctAiFeatureEvidence
        {
            FeatureId = Guid.NewGuid(), FeatureType = "PreviousDayHigh", Symbol = symbol,
            Timeframe = "OneDay", Direction = "Bearish", DetectedAtUtc = _asOf.AddHours(-2),
            ConfirmedAtUtc = _asOf.AddHours(-2), Price = price + 20m, State = "Confirmed",
            SourceFeatureIds = [],
        };
        var scenario = new IctAiScenarioEvidence
        {
            ScenarioId = Guid.NewGuid(), Symbol = symbol, EvaluatedAtUtc = _asOf.AddMinutes(-5),
            Type = "BullishReversal", Direction = "Bullish", State = watching ? "Watching" : "Eligible",
            ConfluenceScore = 11, ModelCode = "SWEEP_MSS_FVG", EntryZoneLow = price,
            EntryZoneHigh = price + 2m, InvalidationPrice = price - 10m,
            Objectives = [new(price + 20m, feature.FeatureId)],
            Factors = [new("SWEEP", 3, true, [feature.FeatureId])],
            EvidenceFeatureIds = [feature.FeatureId], InvalidationRuleCode = "CLOSE_BELOW_STRUCTURAL_LOW",
            InvalidationFeatureId = feature.FeatureId,
        };
        return new() { SourceIctAnalysisRunId = Guid.NewGuid(), RootSymbol = symbol,
            AnalyticalContract = symbol + "U6", TradingDate = new(2026, 8, 20), AsOfUtc = _asOf,
            Session = "NewYorkAM", CurrentPrice = price, Structures = [], Features = [feature],
            Scenarios = [scenario], Warnings = [], DataComplete = true };
    }

    private static IctMarketAiInstrumentOutput Output(IctAiMarketContextInput input)
    {
        var feature = input.Features[0]; var scenario = input.Scenarios[0];
        return new() { Symbol = input.RootSymbol, Bias = "bullish", Decision = "candidate_long",
            MarketSummary = "The supplied deterministic scenario is eligible.",
            DrawOnLiquidity = new() { FeatureId = feature.FeatureId, Type = feature.FeatureType,
                Price = feature.Price!.Value, Reason = "Supplied active liquidity." },
            PrimaryScenario = new() { ScenarioId = scenario.ScenarioId, ModelCode = scenario.ModelCode,
                Direction = scenario.Direction, ScenarioState = scenario.State,
                ConfluenceScore = scenario.ConfluenceScore, Thesis = "The exact scenario remains eligible.",
                EntryZoneLow = scenario.EntryZoneLow, EntryZoneHigh = scenario.EntryZoneHigh,
                InvalidationPrice = scenario.InvalidationPrice,
                Objectives = scenario.Objectives.Select(value => new IctMarketAiObjectiveOutput
                    { Price = value.Price, FeatureId = value.FeatureId, Reason = "Deterministic objective." }).ToArray(),
                RequiredConditionsAlreadySatisfied = ["SWEEP"], RequiredConditionsStillMissing = [],
                SupportingFeatureIds = scenario.EvidenceFeatureIds },
            SupportingFeatureIds = [feature.FeatureId], OpposingFeatureIds = [],
            MissingConfirmations = [], NoTradeConditions = [], RiskWarnings = [], };
    }
}
