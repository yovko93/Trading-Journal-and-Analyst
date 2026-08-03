using TradingCoach.Application.Models;

namespace TradingCoach.Application.Abstractions;

public interface IWeeklyEquityCurveCalculator
{
    IReadOnlyList<WeeklyEquityPointData> Calculate(
        IReadOnlyCollection<WeeklyTradeInput> trades,
        decimal? balanceBaseline = null);
}

public interface IWeeklyBreakdownGenerator
{
    IReadOnlyList<WeeklyReviewBreakdownData> Generate(
        IReadOnlyCollection<WeeklyTradeInput> trades,
        WeeklyStatisticsContext context);
}

public interface IWeeklyPatternDetector
{
    IReadOnlyList<DetectedWeeklyPattern> Detect(
        WeeklyStatisticsResult statistics,
        IReadOnlyCollection<WeeklyReviewBreakdownData> breakdowns,
        IReadOnlyCollection<WeeklyTradeInput> trades,
        TimeZoneInfo timeZone);
}

public interface IWeeklyInputHasher
{
    string Calculate(IReadOnlyCollection<WeeklyTradeInput> trades);
}
