using TradingCoach.Application.Models;

namespace TradingCoach.Application.Abstractions;

public interface IWeeklyStatisticsCalculator
{
    WeeklyStatisticsResult Calculate(
        IReadOnlyCollection<WeeklyTradeInput> trades,
        WeeklyStatisticsContext context);
}
