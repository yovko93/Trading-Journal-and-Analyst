using FluentAssertions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class WeeklyPatternDetectorTests
{
    private readonly WeeklyStatisticsCalculator _statistics = WeeklyTestData.Statistics();
    private readonly WeeklyBreakdownGenerator _breakdowns;
    private readonly WeeklyPatternDetector _detector = new();

    public WeeklyPatternDetectorTests()
    {
        _breakdowns = new(_statistics);
    }

    [Fact]
    public void DetectsStrongestAndWeakestSetupsWithSupportingTrades()
    {
        var trades = SetupTrades("Winner", 50m).Concat(SetupTrades("Loser", -40m)).ToArray();

        var findings = Detect(trades);

        findings.Should().Contain(item => item.FindingType == WeeklyFindingType.Strength
            && item.Title.Contains("Winner", StringComparison.Ordinal)
            && item.SupportingTradeIds.Count == 3);
        findings.Should().Contain(item => item.FindingType == WeeklyFindingType.Weakness
            && item.Title.Contains("Loser", StringComparison.Ordinal)
            && item.SupportingTradeIds.Count == 3);
    }

    [Fact]
    public void InsufficientSetupSampleProducesNoSetupFinding()
    {
        var findings = Detect([WeeklyTestData.Trade(20m, setup: "Small"), WeeklyTestData.Trade(20m, 1, setup: "Small")]);

        findings.Should().NotContain(item => item.FindingType == WeeklyFindingType.Strength
            || item.FindingType == WeeklyFindingType.Weakness);
    }

    [Fact]
    public void DetectsPlanViolationImpact()
    {
        var trades = Enumerable.Range(0, 3).Select(i => WeeklyTestData.Trade(50m, i, followedPlan: true))
            .Concat(Enumerable.Range(3, 3).Select(i => WeeklyTestData.Trade(-50m, i, followedPlan: false)))
            .ToArray();

        Detect(trades).Should().ContainSingle(item => item.FindingType == WeeklyFindingType.RuleViolation)
            .Which.SupportingTradeIds.Should().HaveCount(3);
    }

    [Fact]
    public void DetectsBestWorstSessionAndNegativeEmotion()
    {
        var best = Enumerable.Range(0, 3).Select(i => WeeklyTestData.Trade(60m, i, session: TradingSession.NewYorkAm));
        var worst = Enumerable.Range(3, 3).Select(i => WeeklyTestData.Trade(-40m, i, session: TradingSession.London, emotion: TraderEmotion.Fomo));

        var findings = Detect(best.Concat(worst).ToArray());

        findings.Should().Contain(item => item.Title.StartsWith("Best session", StringComparison.Ordinal));
        findings.Should().Contain(item => item.Title.StartsWith("Worst session", StringComparison.Ordinal));
        findings.Should().Contain(item => item.FindingType == WeeklyFindingType.BehavioralPattern);
    }

    [Fact]
    public void DetectsLossConcentrationOvertradingAndLosingStreak()
    {
        var trades = Enumerable.Range(0, 7)
            .Select(i => WeeklyTestData.Trade(-20m, i, instrument: "NQ", setup: "Losses"))
            .ToArray();

        var findings = Detect(trades);

        findings.Should().Contain(item => item.Title.StartsWith("Loss concentration", StringComparison.Ordinal));
        findings.Should().Contain(item => item.Title.StartsWith("High losing trade count", StringComparison.Ordinal));
        findings.Should().Contain(item => item.Title.StartsWith("Consecutive-loss", StringComparison.Ordinal));
        findings.Should().OnlyContain(item => item.SupportingTradeIds.Count > 0);
    }

    [Fact]
    public void FindingWordingDoesNotClaimCausationOrSignificance()
    {
        var allText = string.Join(' ', Detect(SetupTrades("Weak", -50m).ToArray())
            .Select(item => $"{item.Title} {item.Description} {item.Recommendation}"));

        allText.Should().NotContainEquivalentOf("statistically significant");
        allText.Should().NotContainEquivalentOf("caused");
        allText.Should().NotContainEquivalentOf("proves");
        allText.Should().NotContainEquivalentOf("guaranteed");
    }

    private IReadOnlyList<DetectedWeeklyPattern> Detect(IReadOnlyCollection<WeeklyTradeInput> trades)
    {
        var context = WeeklyTestData.Context();
        return _detector.Detect(
            _statistics.Calculate(trades, context),
            _breakdowns.Generate(trades, context),
            trades,
            context.TimeZone);
    }

    private static IEnumerable<WeeklyTradeInput> SetupTrades(string setup, decimal result) =>
        Enumerable.Range(0, 3).Select(index => WeeklyTestData.Trade(result, index, setup: setup));
}
