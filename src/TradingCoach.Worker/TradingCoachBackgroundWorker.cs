namespace TradingCoach.Worker;

public sealed partial class TradingCoachBackgroundWorker(
    ILogger<TradingCoachBackgroundWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        finally
        {
            LogStopped(logger);
        }
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "TradingCoach worker started. Scheduled jobs are intentionally disabled for this milestone.")]
    private static partial void LogStarted(ILogger logger);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "TradingCoach worker stopped.")]
    private static partial void LogStopped(ILogger logger);
}
