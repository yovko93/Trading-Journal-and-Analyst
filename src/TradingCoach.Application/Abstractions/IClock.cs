namespace TradingCoach.Application.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
