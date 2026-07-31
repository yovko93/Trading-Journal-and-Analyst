using TradingCoach.Application.Abstractions;

namespace TradingCoach.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
