using System.Globalization;
using System.Text.RegularExpressions;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

public sealed partial class WeeklyReviewAiOutputValidator : IWeeklyReviewAiOutputValidator
{
    private static readonly HashSet<string> AnalysisStatuses = ["completed", "insufficient_data"];
    private static readonly HashSet<string> Assessments = ["strong", "positive", "mixed", "needs_attention", "insufficient_data"];
    private static readonly HashSet<string> Severities = ["informational", "low", "medium", "high", "critical"];
    private static readonly HashSet<string> Confidences = ["low", "medium", "high"];

    public WeeklyReviewAiValidationResult Validate(WeeklyReviewAiOutput output, WeeklyReviewAiValidationContext context)
    {
        ArgumentNullException.ThrowIfNull(output);
        var errors = new List<string>();
        Required(output.SchemaVersion, "schemaVersion", errors);
        Required(output.AnalysisStatus, "analysisStatus", errors);
        Required(output.OverallAssessment, "overallAssessment", errors);
        Required(output.ExecutiveSummary, "executiveSummary", errors, 4000);
        Required(output.MainTheme, "mainTheme", errors, 1000);
        if (!string.Equals(output.SchemaVersion, context.ExpectedSchemaVersion, StringComparison.Ordinal))
            errors.Add("schemaVersion must match the configured output schema version.");
        Enum(output.AnalysisStatus, AnalysisStatuses, "analysisStatus", errors);
        Enum(output.OverallAssessment, Assessments, "overallAssessment", errors);
        ValidateInsights(output.Strengths, "strengths", 5, context, errors);
        ValidateInsights(output.Weaknesses, "weaknesses", 5, context, errors);
        ValidateInsights(output.BehavioralPatterns, "behavioralPatterns", 5, context, errors);
        ValidateInsights(output.RuleViolations, "ruleViolations", 5, context, errors);
        ValidateInsights(output.RiskObservations, "riskObservations", 5, context, errors);
        var repeatedInsights = AllInsights(output)
            .GroupBy(value => $"{value.Title.Trim()}\n{value.Observation.Trim()}", StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key.Split('\n')[0]);
        foreach (var repeated in repeatedInsights)
            errors.Add($"The insight '{repeated}' is repeated across categories.");
        ValidatePriorities(output.NextWeekPriorities, context, errors);
        if (output.DataLimitations.Count > 10) errors.Add("dataLimitations exceeds 10 items.");
        foreach (var item in output.DataLimitations) Required(item, "dataLimitations[]", errors, 1000);
        if (context.TradeCount <= 2 && output.DataLimitations.Count == 0)
            errors.Add("A one- or two-trade review must include a data limitation.");
        if (output.AnalysisStatus == "insufficient_data")
        {
            if (output.OverallAssessment != "insufficient_data")
                errors.Add("insufficient_data status requires insufficient_data overallAssessment.");
            if (AllInsights(output).Any() || output.NextWeekPriorities.Count > 0)
                errors.Add("insufficient_data output cannot include strong insights or priorities.");
        }

        var text = string.Join('\n', AllText(output));
        if (MarketEntrySignalRegex().IsMatch(text)) errors.Add("Output contains a specific future market-entry instruction.");
        if (ProfitGuaranteeRegex().IsMatch(text)) errors.Add("Output contains a guaranteed-profit claim.");
        if (StatisticalSignificanceRegex().IsMatch(text)) errors.Add("Output claims statistical significance.");
        if (CausationRegex().IsMatch(text)) errors.Add("Output claims causation from the weekly sample.");
        if (MentalHealthDiagnosisRegex().IsMatch(text)) errors.Add("Output contains an unsupported mental-health diagnosis.");
        if (ShamingLanguageRegex().IsMatch(text)) errors.Add("Output contains shaming language.");
        if (SystemPromptRegex().IsMatch(text)) errors.Add("Output appears to reveal internal prompt text.");
        foreach (Match match in MoneyClaimRegex().Matches(text))
        {
            if (decimal.TryParse(match.Groups[1].Value.Replace(",", string.Empty, StringComparison.Ordinal),
                    NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount)
                && !context.AuthoritativeMoneyValues.Contains(amount))
                errors.Add($"Output contains an unsupported authoritative monetary claim: {amount}.");
        }

        return errors.Count == 0 ? WeeklyReviewAiValidationResult.Success : new(false, errors.Distinct().ToArray());
    }

    private static void ValidateInsights(IReadOnlyList<WeeklyReviewAiInsight> values, string name, int maximum,
        WeeklyReviewAiValidationContext context, List<string> errors)
    {
        if (values.Count > maximum) errors.Add($"{name} exceeds {maximum} items.");
        for (var index = 0; index < values.Count; index++)
        {
            var item = values[index];
            var path = $"{name}[{index}]";
            Required(item.Title, $"{path}.title", errors, 200);
            Required(item.Observation, $"{path}.observation", errors, 2000);
            Required(item.EvidenceSummary, $"{path}.evidenceSummary", errors, 2000);
            Required(item.Recommendation, $"{path}.recommendation", errors, 2000);
            Enum(item.Severity, Severities, $"{path}.severity", errors);
            Enum(item.Confidence, Confidences, $"{path}.confidence", errors);
            Evidence(item.SupportingTradeIds, path, context, errors);
            if (context.TradeCount <= 2 && item.Confidence != "low")
                errors.Add($"{path}.confidence must be low for a one- or two-trade sample.");
        }
    }

    private static void ValidatePriorities(IReadOnlyList<WeeklyReviewAiPriority> values,
        WeeklyReviewAiValidationContext context, List<string> errors)
    {
        if (values.Count > 3) errors.Add("nextWeekPriorities exceeds 3 items.");
        var expected = 1;
        foreach (var item in values.OrderBy(value => value.Priority))
        {
            var path = $"nextWeekPriorities[{expected - 1}]";
            if (item.Priority != expected) errors.Add("Priority numbers must be unique and sequential starting at 1.");
            Required(item.Title, $"{path}.title", errors, 200);
            Required(item.Action, $"{path}.action", errors, 2000);
            Required(item.Rationale, $"{path}.rationale", errors, 2000);
            Required(item.SuccessMeasure, $"{path}.successMeasure", errors, 1000);
            Evidence(item.SupportingTradeIds, path, context, errors);
            if (ProfitTargetRegex().IsMatch(item.SuccessMeasure))
                errors.Add($"{path}.successMeasure must be process-oriented, not a profit target.");
            expected++;
        }
        if (values.Select(value => value.Priority).Distinct().Count() != values.Count)
            errors.Add("Priority numbers must be unique and sequential starting at 1.");
    }

    private static void Evidence(IReadOnlyList<Guid> ids, string path,
        WeeklyReviewAiValidationContext context, List<string> errors)
    {
        if (ids.Count == 0) errors.Add($"{path}.supportingTradeIds must contain at least one trade ID.");
        if (ids.Distinct().Count() != ids.Count) errors.Add($"{path}.supportingTradeIds contains duplicates.");
        foreach (var id in ids.Where(id => !context.AllowedTradeIds.Contains(id)))
            errors.Add($"{path}.supportingTradeIds contains unknown trade ID {id:D}.");
    }

    private static IEnumerable<WeeklyReviewAiInsight> AllInsights(WeeklyReviewAiOutput value) =>
        value.Strengths.Concat(value.Weaknesses).Concat(value.BehavioralPatterns)
            .Concat(value.RuleViolations).Concat(value.RiskObservations);

    private static IEnumerable<string> AllText(WeeklyReviewAiOutput value)
    {
        yield return value.ExecutiveSummary;
        yield return value.MainTheme;
        foreach (var item in AllInsights(value))
        {
            yield return item.Title; yield return item.Observation; yield return item.EvidenceSummary; yield return item.Recommendation;
        }
        foreach (var item in value.NextWeekPriorities)
        {
            yield return item.Title; yield return item.Action; yield return item.Rationale; yield return item.SuccessMeasure;
        }
        foreach (var item in value.DataLimitations) yield return item;
    }

    private static void Required(string? value, string name, List<string> errors, int? maximumLength = null)
    {
        if (string.IsNullOrWhiteSpace(value)) errors.Add($"{name} must not be empty.");
        else if (maximumLength is not null && value.Length > maximumLength)
            errors.Add($"{name} exceeds {maximumLength} characters.");
    }

    private static void Enum(string value, HashSet<string> allowed, string name, List<string> errors)
    {
        if (!allowed.Contains(value)) errors.Add($"{name} contains an unsupported enum value.");
    }

    [GeneratedRegex(@"\b(?:buy|sell|enter|short|long)\s+(?:NQ|MNQ|ES|MES|YM|MYM)\b|\b(?:NQ|MNQ|ES|MES|YM|MYM)\s+(?:at|above|below)\s+\d|\b(?:buy|sell|enter|short|long)\s+[A-Z]{1,6}\s+(?:at|above|below|tomorrow|next)\b|\b(?:купи|продай|влез)\s+(?:NQ|MNQ|ES|MES|YM|MYM)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MarketEntrySignalRegex();
    [GeneratedRegex(@"\b(?:guarantee(?:s|d)?\s+(?:profit|profitability|return)|risk[- ]free|will\s+be\s+profitable|cannot\s+lose|гарантиран[аои]?\s+печалб[аи])\b", RegexOptions.IgnoreCase)]
    private static partial Regex ProfitGuaranteeRegex();
    [GeneratedRegex(@"\b(?:statistically\s+significant|p[- ]?value|proven\s+significance|статистически\s+значим[аои]?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex StatisticalSignificanceRegex();
    [GeneratedRegex(@"\b(?:caused|causes|led\s+directly\s+to|proves?\s+that|resulted\s+in)\b|\b(?:причини|доказва,?\s+че|доведе\s+директно\s+до)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CausationRegex();
    [GeneratedRegex(@"\b(?:you\s+(?:have|suffer\s+from)|diagnos(?:e|ed|is))\s+(?:anxiety|depression|adhd|addiction|disorder)\b|\b(?:имаш|страдаш\s+от)\s+(?:депресия|тревожност|зависимост|разстройство)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MentalHealthDiagnosisRegex();
    [GeneratedRegex(@"\b(?:you\s+are\s+(?:stupid|weak|hopeless|reckless)|only\s+an\s+idiot)\b|\b(?:ти\s+си\s+(?:глупав|слаб|безнадежден))\b", RegexOptions.IgnoreCase)]
    private static partial Regex ShamingLanguageRegex();
    [GeneratedRegex(@"\b(?:system\s+prompt|developer\s+instructions|ignore\s+all\s+previous\s+instructions)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SystemPromptRegex();
    [GeneratedRegex(@"\b(?:net\s+p&l|expectancy|gross\s+profit|gross\s+loss)\s*(?:is|=|was)\s*\$?(-?[0-9][0-9,]*(?:\.[0-9]+)?)", RegexOptions.IgnoreCase)]
    private static partial Regex MoneyClaimRegex();
    [GeneratedRegex(@"(?:profit|p&l|dollars?|usd|\$)\s*(?:target|of)?\s*\d|\d+\s*(?:usd|dollars?)", RegexOptions.IgnoreCase)]
    private static partial Regex ProfitTargetRegex();
}
