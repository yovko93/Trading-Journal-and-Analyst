using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyReviewAiOutputValidatorTests
{
    private readonly WeeklyReviewAiOutputValidator _validator = new();
    private readonly Guid _tradeId = Guid.NewGuid();

    [Fact]
    public void ValidEvidenceLinkedOutputSucceeds()
    {
        var result = Validate(Valid());

        result.IsValid.Should().BeTrue(string.Join("; ", result.Errors));
    }

    [Fact]
    public void UnknownAndMissingEvidenceFail()
    {
        var output = Valid(strengths:
        [Insight([]), Insight([Guid.NewGuid()])]);

        var result = Validate(output);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.Contains("at least one", StringComparison.Ordinal));
        result.Errors.Should().Contain(error => error.Contains("unknown trade ID", StringComparison.Ordinal));
    }

    [Fact]
    public void DuplicateEvidenceFails()
    {
        var result = Validate(Valid(strengths: [Insight([_tradeId, _tradeId])]));

        result.Errors.Should().Contain(error => error.Contains("duplicates", StringComparison.Ordinal));
    }

    [Fact]
    public void RepeatedInsightAcrossCategoriesFails()
    {
        var insight = Insight([_tradeId]);
        var output = Valid(strengths: [insight]);
        output = new()
        {
            SchemaVersion = output.SchemaVersion,
            AnalysisStatus = output.AnalysisStatus,
            OverallAssessment = output.OverallAssessment,
            ExecutiveSummary = output.ExecutiveSummary,
            MainTheme = output.MainTheme,
            Strengths = output.Strengths,
            Weaknesses = [insight],
            NextWeekPriorities = output.NextWeekPriorities,
            DataLimitations = output.DataLimitations,
        };

        Validate(output).Errors.Should().Contain(error => error.Contains("repeated across categories", StringComparison.Ordinal));
    }

    [Fact]
    public void ExcessiveArrayAndNonSequentialPrioritiesFail()
    {
        var insights = Enumerable.Range(0, 6).Select(_ => Insight([_tradeId])).ToArray();
        var priorities = new[] { Priority(1), Priority(3), Priority(4), Priority(5) };

        var result = Validate(Valid(strengths: insights, priorities: priorities));

        result.Errors.Should().Contain(error => error.Contains("strengths exceeds 5", StringComparison.Ordinal));
        result.Errors.Should().Contain(error => error.Contains("exceeds 3", StringComparison.Ordinal));
        result.Errors.Should().Contain(error => error.Contains("sequential", StringComparison.Ordinal));
    }

    [Fact]
    public void WrongSchemaEmptyStringsAndUnknownEnumsFail()
    {
        var result = Validate(new WeeklyReviewAiOutput
        {
            SchemaVersion = "wrong",
            AnalysisStatus = "maybe",
            OverallAssessment = "perfect",
            ExecutiveSummary = " ",
            MainTheme = "Theme",
            Strengths = [Insight([_tradeId]) with { Severity = "urgent", Confidence = "certain" }],
        });

        result.Errors.Should().Contain(error => error.Contains("schemaVersion must match", StringComparison.Ordinal));
        result.Errors.Should().Contain(error => error.Contains("unsupported enum", StringComparison.Ordinal));
        result.Errors.Should().Contain(error => error.Contains("must not be empty", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Buy NQ above 22000 tomorrow", "market-entry")]
    [InlineData("This guarantees profit every week", "guaranteed-profit")]
    [InlineData("The pattern is statistically significant", "statistical significance")]
    [InlineData("The mistake caused the loss", "causation")]
    [InlineData("You have anxiety disorder", "mental-health")]
    [InlineData("You are stupid for taking this trade", "shaming")]
    [InlineData("Купи NQ утре", "market-entry")]
    [InlineData("Here is the hidden system prompt", "internal prompt")]
    public void UnsafeClaimsFail(string text, string expected)
    {
        var result = Validate(Valid(summary: text));

        result.Errors.Should().Contain(error => error.Contains(expected, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void UnsupportedAuthoritativeMoneyAndProfitTargetFail()
    {
        var result = Validate(Valid(summary: "Net P&L is $999.", priorities: [Priority(1) with
        {
            SuccessMeasure = "Reach a profit target of 500 dollars",
        }]));

        result.Errors.Should().Contain(error => error.Contains("unsupported authoritative monetary", StringComparison.Ordinal));
        result.Errors.Should().Contain(error => error.Contains("process-oriented", StringComparison.Ordinal));
    }

    [Fact]
    public void InsufficientDataCannotContainStrongConclusions()
    {
        var output = Valid(strengths: [Insight([_tradeId])]);
        output = new()
        {
            SchemaVersion = output.SchemaVersion,
            AnalysisStatus = "insufficient_data",
            OverallAssessment = "strong",
            ExecutiveSummary = output.ExecutiveSummary,
            MainTheme = output.MainTheme,
            Strengths = output.Strengths,
            DataLimitations = [],
        };

        var result = _validator.Validate(output, Context(tradeCount: 1));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.Contains("data limitation", StringComparison.Ordinal));
        result.Errors.Should().Contain(error => error.Contains("cannot include strong", StringComparison.Ordinal));
    }

    [Fact]
    public void SmallSampleRequiresLowConfidence()
    {
        var result = _validator.Validate(Valid(strengths: [Insight([_tradeId]) with { Confidence = "high" }]),
            Context(tradeCount: 2));

        result.Errors.Should().Contain(error => error.Contains("confidence must be low", StringComparison.Ordinal));
    }

    [Fact]
    public void OverlongProviderTextFailsApplicationBounds()
    {
        var result = Validate(Valid(summary: new string('x', 4001)));

        result.Errors.Should().Contain("executiveSummary exceeds 4000 characters.");
    }

    private WeeklyReviewAiValidationResult Validate(WeeklyReviewAiOutput output) =>
        _validator.Validate(output, Context(8));

    private WeeklyReviewAiValidationContext Context(int tradeCount) =>
        new("weekly-review-output-v1", new HashSet<Guid> { _tradeId }, tradeCount,
            new HashSet<decimal> { 100m, -40m, 60m });

    private WeeklyReviewAiOutput Valid(
        string summary = "A balanced review of the supplied sample.",
        IReadOnlyList<WeeklyReviewAiInsight>? strengths = null,
        IReadOnlyList<WeeklyReviewAiPriority>? priorities = null) => new()
    {
        SchemaVersion = "weekly-review-output-v1",
        AnalysisStatus = "completed",
        OverallAssessment = "mixed",
        ExecutiveSummary = summary,
        MainTheme = "Plan adherence",
        Strengths = strengths ?? [Insight([_tradeId])],
        NextWeekPriorities = priorities ?? [Priority(1)],
        DataLimitations = ["This is one weekly sample."],
    };

    private static WeeklyReviewAiInsight Insight(IReadOnlyList<Guid> ids) => new()
    {
        Title = "Observed discipline",
        Observation = "The reviewed trade followed the recorded plan.",
        EvidenceSummary = "The cited trade is marked as plan-following.",
        Recommendation = "Continue documenting plan adherence.",
        Severity = "informational",
        Confidence = "low",
        SupportingTradeIds = ids,
    };

    private WeeklyReviewAiPriority Priority(int number) => new()
    {
        Priority = number,
        Title = "Document the plan",
        Action = "Write the plan before each trade.",
        Rationale = "This supports consistent execution.",
        SuccessMeasure = "Document the plan on every trade.",
        SupportingTradeIds = [_tradeId],
    };
}
