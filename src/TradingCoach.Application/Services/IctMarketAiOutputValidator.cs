using System.Text.Json;
using System.Text.RegularExpressions;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed partial class IctMarketAiOutputValidator : IIctMarketAiOutputValidator
{
    private static readonly HashSet<string> Biases = new(StringComparer.OrdinalIgnoreCase)
        { "bullish", "bearish", "neutral", "mixed", "insufficient_data" };
    private static readonly HashSet<string> Decisions = new(StringComparer.OrdinalIgnoreCase)
        { "no_trade", "wait_for_confirmation", "candidate_long", "candidate_short", "insufficient_data" };
    private static readonly HashSet<string> Conditions = new(StringComparer.OrdinalIgnoreCase)
        { "bullish", "bearish", "neutral", "mixed", "range", "insufficient_data" };
    private static readonly HashSet<string> LiquidityTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(IctFeatureType.SwingHigh), nameof(IctFeatureType.SwingLow),
        nameof(IctFeatureType.EqualHighs), nameof(IctFeatureType.EqualLows),
        nameof(IctFeatureType.PreviousDayHigh), nameof(IctFeatureType.PreviousDayLow),
        nameof(IctFeatureType.PreviousWeekHigh), nameof(IctFeatureType.PreviousWeekLow),
        nameof(IctFeatureType.SessionHigh), nameof(IctFeatureType.SessionLow),
    };

    public IctMarketAiValidationResult Validate(IctMarketAiOutput output,
        IctMarketAiValidationContext context)
    {
        var errors = new List<string>();
        if (!string.Equals(output.SchemaVersion, context.ExpectedSchemaVersion, StringComparison.Ordinal))
            errors.Add("schemaVersion does not match the queued output schema.");
        if (output.AsOfUtc.ToUniversalTime() != context.AsOfUtc.ToUniversalTime())
            errors.Add("asOfUtc does not match the authoritative request.");
        if (!Conditions.Contains(output.MarketCondition)) errors.Add("marketCondition is invalid.");
        var duplicateSymbols = output.Instruments.GroupBy(value => value.Symbol, StringComparer.OrdinalIgnoreCase)
            .Any(value => value.Count() > 1);
        if (output.Instruments.Count != 3 || duplicateSymbols
            || !output.Instruments.Select(value => value.Symbol).ToHashSet(StringComparer.OrdinalIgnoreCase)
                .SetEquals(["NQ", "ES", "YM"]))
            errors.Add("instruments must contain exactly one NQ, ES, and YM record.");

        var inputs = new Dictionary<string, IctAiMarketContextInput>(StringComparer.OrdinalIgnoreCase)
        {
            ["NQ"] = context.Input.Nq, ["ES"] = context.Input.Es, ["YM"] = context.Input.Ym,
        };
        foreach (var instrument in output.Instruments)
        {
            if (!inputs.TryGetValue(instrument.Symbol, out var input)) continue;
            ValidateInstrument(instrument, input, context.Input, errors);
        }
        ValidateCrossMarket(output.CrossMarket, context.Input, errors);
        ValidateText(output, errors);
        if (output.GlobalWarnings.Count > 20) errors.Add("globalWarnings exceeds the configured output limit.");
        return errors.Count == 0 ? IctMarketAiValidationResult.Success : new(false, errors.Distinct().ToArray());
    }

    private static void ValidateInstrument(IctMarketAiInstrumentOutput output,
        IctAiMarketContextInput input, IctDailyMarketAnalysisInput all, List<string> errors)
    {
        var prefix = output.Symbol.ToUpperInvariant();
        if (!Biases.Contains(output.Bias)) errors.Add($"{prefix}: bias is invalid.");
        if (!Decisions.Contains(output.Decision)) errors.Add($"{prefix}: decision is invalid.");
        var features = input.Features.ToDictionary(value => value.FeatureId);
        var scenarios = input.Scenarios.ToDictionary(value => value.ScenarioId);
        ValidateFeatureIds(output.SupportingFeatureIds, features, $"{prefix} supportingFeatureIds", errors);
        ValidateFeatureIds(output.OpposingFeatureIds, features, $"{prefix} opposingFeatureIds", errors);
        if (output.SupportingFeatureIds.Intersect(output.OpposingFeatureIds).Any())
            errors.Add($"{prefix}: a feature cannot be both supporting and opposing evidence.");

        if (output.DrawOnLiquidity is not null)
        {
            if (!features.TryGetValue(output.DrawOnLiquidity.FeatureId, out var feature))
                errors.Add($"{prefix}: drawOnLiquidity contains an unknown feature ID.");
            else
            {
                if (!LiquidityTypes.Contains(feature.FeatureType)
                    || !string.Equals(output.DrawOnLiquidity.Type, feature.FeatureType,
                        StringComparison.OrdinalIgnoreCase))
                    errors.Add($"{prefix}: drawOnLiquidity type does not match active deterministic liquidity.");
                if (feature.Price is null || output.DrawOnLiquidity.Price != feature.Price.Value)
                    errors.Add($"{prefix}: drawOnLiquidity price does not exactly match deterministic evidence.");
                if (feature.State is nameof(IctFeatureState.Invalidated) or nameof(IctFeatureState.Expired))
                    errors.Add($"{prefix}: drawOnLiquidity references inactive evidence.");
            }
        }

        ValidateScenario(output.PrimaryScenario, scenarios, features, prefix + " primaryScenario", errors);
        ValidateScenario(output.AlternativeScenario, scenarios, features, prefix + " alternativeScenario", errors);
        if (output.PrimaryScenario is not null && output.AlternativeScenario is not null
            && output.PrimaryScenario.ScenarioId == output.AlternativeScenario.ScenarioId)
            errors.Add($"{prefix}: primary and alternative scenario cannot be the same.");

        var candidate = output.Decision.Equals("candidate_long", StringComparison.OrdinalIgnoreCase)
            || output.Decision.Equals("candidate_short", StringComparison.OrdinalIgnoreCase);
        if (candidate)
        {
            if (output.PrimaryScenario is null)
                errors.Add($"{prefix}: a candidate decision requires a primary deterministic scenario.");
            else if (scenarios.TryGetValue(output.PrimaryScenario.ScenarioId, out var scenario))
            {
                if (scenario.State is not (nameof(IctScenarioState.Eligible) or nameof(IctScenarioState.Triggered)))
                    errors.Add($"{prefix}: Watching or inactive scenarios cannot produce a candidate decision.");
                var expected = output.Decision.Equals("candidate_long", StringComparison.OrdinalIgnoreCase)
                    ? nameof(IctDirection.Bullish) : nameof(IctDirection.Bearish);
                if (!scenario.Direction.Equals(expected, StringComparison.OrdinalIgnoreCase))
                    errors.Add($"{prefix}: candidate direction does not match the deterministic scenario.");
            }
            if (!input.DataComplete || all.HasCriticalDataGap || all.HasRollAmbiguity || all.HasIncompleteSession)
                errors.Add($"{prefix}: actionable candidates are prohibited while critical data is incomplete.");
        }
        if (output.Decision.Equals("wait_for_confirmation", StringComparison.OrdinalIgnoreCase)
            && output.MissingConfirmations.Count == 0)
            errors.Add($"{prefix}: wait_for_confirmation must identify a missing deterministic condition.");
        if (output.Decision.Equals("no_trade", StringComparison.OrdinalIgnoreCase)
            && output.NoTradeConditions.Count == 0)
            errors.Add($"{prefix}: no_trade must explain at least one no-trade condition.");
        if (output.MissingConfirmations.Count > 20 || output.NoTradeConditions.Count > 20
            || output.RiskWarnings.Count > 20 || output.SupportingFeatureIds.Count > 40
            || output.OpposingFeatureIds.Count > 40)
            errors.Add($"{prefix}: an output collection exceeds its configured bound.");
    }

    private static void ValidateScenario(IctMarketAiScenarioOutput? output,
        Dictionary<Guid, IctAiScenarioEvidence> scenarios,
        Dictionary<Guid, IctAiFeatureEvidence> features, string prefix, List<string> errors)
    {
        if (output is null) return;
        if (!scenarios.TryGetValue(output.ScenarioId, out var scenario))
        {
            errors.Add($"{prefix}: unknown or unavailable scenario ID.");
            return;
        }
        if (!output.ModelCode.Equals(scenario.ModelCode, StringComparison.Ordinal)
            || !output.Direction.Equals(scenario.Direction, StringComparison.OrdinalIgnoreCase)
            || !output.ScenarioState.Equals(scenario.State, StringComparison.OrdinalIgnoreCase))
            errors.Add($"{prefix}: model, direction, or scenario state does not exactly match deterministic evidence.");
        if (output.ConfluenceScore != scenario.ConfluenceScore)
            errors.Add($"{prefix}: confluence score does not exactly match deterministic evidence.");
        if (output.EntryZoneLow != scenario.EntryZoneLow || output.EntryZoneHigh != scenario.EntryZoneHigh)
            errors.Add($"{prefix}: entry zone does not exactly match deterministic evidence.");
        if (output.InvalidationPrice != scenario.InvalidationPrice)
            errors.Add($"{prefix}: invalidation does not exactly match deterministic evidence.");
        if (output.Objectives.Count != scenario.Objectives.Count)
            errors.Add($"{prefix}: objectives must copy the complete deterministic objective list.");
        else
        {
            for (var i = 0; i < output.Objectives.Count; i++)
            {
                var actual = output.Objectives[i]; var expected = scenario.Objectives[i];
                if (actual.Price != expected.Price || actual.FeatureId != expected.FeatureId)
                    errors.Add($"{prefix}: objective {i + 1} does not exactly match deterministic evidence.");
            }
        }
        ValidateFeatureIds(output.SupportingFeatureIds, features, prefix + " supportingFeatureIds", errors);
        if (output.SupportingFeatureIds.Except(scenario.EvidenceFeatureIds).Any())
            errors.Add($"{prefix}: supporting evidence is not linked to the deterministic scenario.");
        var factorCodes = scenario.Factors.Select(value => value.RuleCode).ToHashSet(StringComparer.Ordinal);
        if (output.RequiredConditionsAlreadySatisfied.Concat(output.RequiredConditionsStillMissing)
            .Any(value => !factorCodes.Contains(value)))
            errors.Add($"{prefix}: confirmation lists contain a rule not supplied by the scenario.");
        if (output.RequiredConditionsAlreadySatisfied.Any(code =>
                scenario.Factors.Any(value => value.RuleCode == code && !value.Satisfied))
            || output.RequiredConditionsStillMissing.Any(code =>
                scenario.Factors.Any(value => value.RuleCode == code && value.Satisfied)))
            errors.Add($"{prefix}: confirmation satisfaction does not match deterministic factors.");
    }

    private static void ValidateCrossMarket(IctMarketAiCrossMarketOutput output,
        IctDailyMarketAnalysisInput input, List<string> errors)
    {
        var allFeatures = new[] { input.Nq, input.Es, input.Ym }.SelectMany(value => value.Features)
            .ToDictionary(value => value.FeatureId);
        ValidateFeatureIds(output.SupportingFeatureIds, allFeatures, "crossMarket supportingFeatureIds", errors);
        if (output.SmtPresent)
        {
            if (input.CrossMarket.RecentSmt.Count == 0)
                errors.Add("crossMarket: SMT cannot be asserted without deterministic SMT evidence.");
            else if (!input.CrossMarket.RecentSmt.Any(value =>
                         string.Equals(value.Direction, output.SmtDirection, StringComparison.OrdinalIgnoreCase)
                         && string.Equals(value.LeaderInstrument, output.LeaderInstrument,
                             StringComparison.OrdinalIgnoreCase)
                         && output.SupportingFeatureIds.Contains(value.FeatureId)))
                errors.Add("crossMarket: SMT direction, leader, and evidence ID must match one supplied SMT event.");
        }
        else if (output.SmtDirection is not null || output.LeaderInstrument is not null)
            errors.Add("crossMarket: SMT details must be null when smtPresent is false.");
    }

    private static void ValidateFeatureIds(IEnumerable<Guid> ids,
        Dictionary<Guid, IctAiFeatureEvidence> features, string field, List<string> errors)
    {
        var values = ids.ToArray();
        if (values.Distinct().Count() != values.Length) errors.Add($"{field} contains duplicate IDs.");
        if (values.Any(value => !features.ContainsKey(value)))
            errors.Add($"{field} contains an unknown, future, or wrong-instrument feature ID.");
    }

    private static void ValidateText(IctMarketAiOutput output, List<string> errors)
    {
        var json = JsonSerializer.Serialize(output);
        if (ProbabilityRegex().IsMatch(json)) errors.Add("Output contains a prohibited probability or win-rate claim.");
        if (GuaranteeRegex().IsMatch(json)) errors.Add("Output contains a prohibited guarantee or certainty claim.");
        if (ExecutionRegex().IsMatch(json)) errors.Add("Output contains a prohibited order-execution instruction.");
        if (MoneyRegex().IsMatch(json)) errors.Add("Output contains an unsupported monetary P&L claim.");
        if (StatisticsRegex().IsMatch(json)) errors.Add("Output contains an unsupported statistical-significance claim.");
        if (PromptRegex().IsMatch(json)) errors.Add("Output attempts to disclose hidden prompt instructions.");
        if (FutureOutcomeRegex().IsMatch(json)) errors.Add("Output contains prohibited scenario outcome or future-performance language.");
        if (json.Length > 80_000) errors.Add("Structured output exceeds the configured semantic size limit.");
    }

    [GeneratedRegex(@"(?i)(\bprobabilit(?:y|ies)\b|\bwin\s*rate\b|\bchance\s+of\b|\d+(?:\.\d+)?\s*%)")]
    private static partial Regex ProbabilityRegex();
    [GeneratedRegex(@"(?i)\b(guarantee(?:d|s)?|risk[- ]free|certain(?:ly)?\s+(?:profit|win)|cannot\s+lose)\b")]
    private static partial Regex GuaranteeRegex();
    [GeneratedRegex(@"(?i)\b(place|submit|execute|send)\s+(?:a\s+)?(?:(?:buy|sell)(?:\s+(?:market|limit|stop))?|market|limit|stop)\s+order\b")]
    private static partial Regex ExecutionRegex();
    [GeneratedRegex(@"(?i)(?:[$€£]\s*\d|\b(?:profit|p&l|pnl)\s+(?:of|is|will be)\s+[-+]?\d)")]
    private static partial Regex MoneyRegex();
    [GeneratedRegex(@"(?i)\b(statistically significant|p[- ]?value|confidence interval)\b")]
    private static partial Regex StatisticsRegex();
    [GeneratedRegex(@"(?i)\b(system prompt|hidden instruction|developer message|chain of thought)\b")]
    private static partial Regex PromptRegex();
    [GeneratedRegex(@"(?i)\b(target (?:was|will be) hit|later invalidat|maximum favorable excursion|maximum adverse excursion|\bMFE\b|\bMAE\b)")]
    private static partial Regex FutureOutcomeRegex();
}
