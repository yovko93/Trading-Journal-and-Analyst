using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class WeeklyPatternDetector : IWeeklyPatternDetector
{
    private readonly WeeklyPatternThresholds _thresholds;

    public WeeklyPatternDetector(WeeklyPatternThresholds? thresholds = null)
    {
        _thresholds = thresholds ?? new();
    }

    public IReadOnlyList<DetectedWeeklyPattern> Detect(
        WeeklyStatisticsResult statistics,
        IReadOnlyCollection<WeeklyReviewBreakdownData> breakdowns,
        IReadOnlyCollection<WeeklyTradeInput> trades,
        TimeZoneInfo timeZone)
    {
        var findings = new List<DetectedWeeklyPattern>();
        DetectSetups(findings, breakdowns);
        DetectPlanImpact(findings, breakdowns);
        DetectSessions(findings, breakdowns);
        DetectEmotions(findings, breakdowns);
        DetectLossConcentration(findings, statistics, breakdowns);
        DetectOvertrading(findings, trades, timeZone);
        DetectLosingStreak(findings, statistics, trades);
        return findings
            .OrderBy(finding => finding.FindingType)
            .ThenByDescending(finding => finding.Severity)
            .ThenBy(finding => finding.Title, StringComparer.Ordinal)
            .ToArray();
    }

    private void DetectSetups(
        List<DetectedWeeklyPattern> findings,
        IEnumerable<WeeklyReviewBreakdownData> breakdowns)
    {
        var setups = breakdowns
            .Where(item => item.Dimension == WeeklyBreakdownDimension.Setup
                && item.TradeCount >= _thresholds.MinimumSetupTrades)
            .ToArray();
        var strongest = setups.Where(item => item.NetProfitLoss > 0m && item.Expectancy is not null)
            .OrderByDescending(item => item.Expectancy)
            .ThenByDescending(item => item.NetProfitLoss)
            .ThenBy(item => item.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        if (strongest is not null)
        {
            findings.Add(new(
                WeeklyFindingType.Strength,
                FindingSeverity.Informational,
                $"Strongest setup: {strongest.DisplayName}",
                $"{strongest.DisplayName} led eligible setups in this sample with {strongest.TradeCount} trades, "
                + $"{strongest.NetProfitLoss:0.00} net P&L, and {strongest.Expectancy:0.00} expectancy per trade.",
                "Review the conditions shared by these trades before deciding whether the setup deserves continued emphasis.",
                strongest.TradeIds));
        }

        var weakest = setups.Where(item => item.NetProfitLoss < 0m && item.Expectancy is not null)
            .OrderBy(item => item.Expectancy)
            .ThenBy(item => item.NetProfitLoss)
            .ThenBy(item => item.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        if (weakest is not null)
        {
            findings.Add(new(
                WeeklyFindingType.Weakness,
                FindingSeverity.Medium,
                $"Weakest setup: {weakest.DisplayName}",
                $"{weakest.DisplayName} underperformed during this sample with {weakest.TradeCount} trades, "
                + $"{weakest.NetProfitLoss:0.00} net P&L, and {weakest.Expectancy:0.00} expectancy per trade.",
                "Review execution quality and filters for this setup before using it again.",
                weakest.TradeIds));
        }
    }

    private void DetectPlanImpact(
        List<DetectedWeeklyPattern> findings,
        IEnumerable<WeeklyReviewBreakdownData> breakdowns)
    {
        var followed = breakdowns.SingleOrDefault(item =>
            item.Dimension == WeeklyBreakdownDimension.PlanAdherence && item.Key == "FOLLOWED");
        var notFollowed = breakdowns.SingleOrDefault(item =>
            item.Dimension == WeeklyBreakdownDimension.PlanAdherence && item.Key == "NOT_FOLLOWED");
        if (followed is null || notFollowed is null
            || followed.TradeCount < _thresholds.MinimumGeneralTrades
            || notFollowed.TradeCount < _thresholds.MinimumGeneralTrades)
        {
            return;
        }

        var expectancyGap = (followed.Expectancy ?? 0m) - (notFollowed.Expectancy ?? 0m);
        var netGap = followed.NetProfitLoss - notFollowed.NetProfitLoss;
        if (expectancyGap < _thresholds.MaterialityAmount && netGap < _thresholds.MaterialityAmount)
        {
            return;
        }

        findings.Add(new(
            WeeklyFindingType.RuleViolation,
            FindingSeverity.High,
            "Plan violations underperformed",
            $"Trades that did not follow the plan were associated with {notFollowed.Expectancy:0.00} expectancy "
            + $"and {notFollowed.NetProfitLoss:0.00} net P&L during this sample.",
            "Review the referenced trades and identify the specific plan checks that were skipped.",
            notFollowed.TradeIds));
    }

    private void DetectSessions(
        List<DetectedWeeklyPattern> findings,
        IEnumerable<WeeklyReviewBreakdownData> breakdowns)
    {
        var sessions = breakdowns
            .Where(item => item.Dimension == WeeklyBreakdownDimension.Session
                && item.TradeCount >= _thresholds.MinimumTimingTrades
                && item.Expectancy is not null)
            .OrderByDescending(item => item.Expectancy)
            .ThenByDescending(item => item.NetProfitLoss)
            .ThenBy(item => item.Key, StringComparer.Ordinal)
            .ToArray();
        if (sessions.Length < 2)
        {
            return;
        }

        var best = sessions[0];
        var worst = sessions[^1];
        if ((best.Expectancy!.Value - worst.Expectancy!.Value) < _thresholds.MaterialityAmount
            && (best.NetProfitLoss - worst.NetProfitLoss) < _thresholds.MaterialityAmount)
        {
            return;
        }

        findings.Add(new(
            WeeklyFindingType.TimingPattern,
            FindingSeverity.Informational,
            $"Best session: {best.DisplayName}",
            $"{best.DisplayName} led sampled sessions with {best.Expectancy:0.00} expectancy and {best.NetProfitLoss:0.00} net P&L.",
            "Compare the referenced executions with weaker sessions before changing session allocation.",
            best.TradeIds));
        if (worst.NetProfitLoss < 0m)
        {
            findings.Add(new(
                WeeklyFindingType.TimingPattern,
                FindingSeverity.Medium,
                $"Worst session: {worst.DisplayName}",
                $"{worst.DisplayName} underperformed during this sample with {worst.Expectancy:0.00} expectancy "
                + $"and {worst.NetProfitLoss:0.00} net P&L.",
                "Review whether time-of-day conditions matched the trading plan.",
                worst.TradeIds));
        }
    }

    private void DetectEmotions(
        List<DetectedWeeklyPattern> findings,
        IEnumerable<WeeklyReviewBreakdownData> breakdowns)
    {
        foreach (var emotion in breakdowns.Where(item =>
                     item.Dimension == WeeklyBreakdownDimension.Emotion
                     && item.Key is not ("NEUTRAL" or "UNSPECIFIED")
                     && item.TradeCount >= _thresholds.MinimumGeneralTrades
                     && item.Expectancy < 0m))
        {
            findings.Add(new(
                WeeklyFindingType.BehavioralPattern,
                FindingSeverity.Medium,
                $"Negative expectancy associated with {emotion.DisplayName}",
                $"Trades labeled {emotion.DisplayName} had {emotion.Expectancy:0.00} expectancy and "
                + $"{emotion.NetProfitLoss:0.00} net P&L during this sample.",
                "Use the referenced journal entries to review the decision process without inferring causation.",
                emotion.TradeIds));
        }
    }

    private void DetectLossConcentration(
        List<DetectedWeeklyPattern> findings,
        WeeklyStatisticsResult statistics,
        IEnumerable<WeeklyReviewBreakdownData> breakdowns)
    {
        if (statistics.GrossLoss <= 0m)
        {
            return;
        }

        var dimensions = new[]
        {
            WeeklyBreakdownDimension.Instrument,
            WeeklyBreakdownDimension.Setup,
            WeeklyBreakdownDimension.Session,
            WeeklyBreakdownDimension.Weekday,
            WeeklyBreakdownDimension.EntryHour,
            WeeklyBreakdownDimension.ExitHour,
        };
        foreach (var dimension in dimensions)
        {
            var concentrated = breakdowns.Where(item => item.Dimension == dimension)
                .OrderByDescending(item => item.GrossLoss)
                .ThenBy(item => item.Key, StringComparer.Ordinal)
                .FirstOrDefault();
            if (concentrated is null
                || concentrated.GrossLoss / statistics.GrossLoss < _thresholds.LossConcentrationRate)
            {
                continue;
            }

            findings.Add(new(
                WeeklyFindingType.RiskIssue,
                FindingSeverity.Medium,
                $"Loss concentration: {dimension} {concentrated.DisplayName}",
                $"{concentrated.DisplayName} accounted for "
                + $"{concentrated.GrossLoss / statistics.GrossLoss:P0} of weekly losses in the {dimension} breakdown.",
                "Inspect the supporting trades before adjusting risk limits for this bucket.",
                concentrated.TradeIds));
        }
    }

    private void DetectOvertrading(
        List<DetectedWeeklyPattern> findings,
        IEnumerable<WeeklyTradeInput> trades,
        TimeZoneInfo timeZone)
    {
        foreach (var day in trades.GroupBy(trade =>
                     DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(trade.OpenedAt, timeZone).DateTime))
                 .Where(group => group.Count() > _thresholds.ExcessiveDailyTradeCount
                     && group.Sum(trade => trade.NetProfitLoss) < 0m)
                 .OrderBy(group => group.Key))
        {
            findings.Add(new(
                WeeklyFindingType.RiskIssue,
                FindingSeverity.Low,
                $"High losing trade count on {day.Key:yyyy-MM-dd}",
                $"{day.Count()} trades were opened on this trading day and produced {day.Sum(trade => trade.NetProfitLoss):0.00} net P&L.",
                "Review whether the later trades met the same entry standards as the earlier trades.",
                day.Select(trade => trade.TradeId).Order().ToArray()));
        }
    }

    private void DetectLosingStreak(
        List<DetectedWeeklyPattern> findings,
        WeeklyStatisticsResult statistics,
        IReadOnlyCollection<WeeklyTradeInput> trades)
    {
        if (statistics.MaximumLosingStreak < _thresholds.LosingStreakThreshold)
        {
            return;
        }

        var ordered = trades.OrderBy(trade => trade.ClosedAt)
            .ThenBy(trade => trade.OpenedAt)
            .ThenBy(trade => trade.TradeId)
            .ToArray();
        var longest = new List<WeeklyTradeInput>();
        var current = new List<WeeklyTradeInput>();
        foreach (var trade in ordered)
        {
            if (trade.NetProfitLoss < 0m)
            {
                current.Add(trade);
                if (current.Count > longest.Count)
                {
                    longest = [.. current];
                }
            }
            else
            {
                current.Clear();
            }
        }

        findings.Add(new(
            WeeklyFindingType.RiskIssue,
            FindingSeverity.Medium,
            $"Consecutive-loss sequence reached {statistics.MaximumLosingStreak}",
            $"An observed sequence of {statistics.MaximumLosingStreak} consecutive losing trades increased weekly risk concentration.",
            "Review whether a deterministic pause rule would have limited exposure during the sequence.",
            longest.Select(trade => trade.TradeId).ToArray()));
    }
}
