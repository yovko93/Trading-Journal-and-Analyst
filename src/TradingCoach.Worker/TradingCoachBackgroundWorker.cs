using TradingCoach.Application.Models;
using TradingCoach.Application.Services;

namespace TradingCoach.Worker;

public sealed partial class TradingCoachBackgroundWorker(
    IServiceScopeFactory scopeFactory,
    WeeklyReviewAiRuntimeSettings settings,
    ILogger<TradingCoachBackgroundWorker> logger) : BackgroundService
{
    private readonly string _workerId = $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger, _workerId, settings.Enabled);
        if (!settings.Enabled)
        {
            try { await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            LogStopped(logger, _workerId);
            return;
        }

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var processed = false;
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    processed = await scope.ServiceProvider.GetRequiredService<IWeeklyReviewAiJobProcessor>()
                        .ProcessNextAsync(_workerId, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    LogProcessingFailure(logger, exception);
                }

                if (!processed)
                    await Task.Delay(settings.PollInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            LogStopped(logger, _workerId);
        }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information,
        Message = "TradingCoach Worker {WorkerId} started. Weekly AI queue enabled: {Enabled}.")]
    private static partial void LogStarted(ILogger logger, string workerId, bool enabled);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "TradingCoach Worker {WorkerId} stopped.")]
    private static partial void LogStopped(ILogger logger, string workerId);

    [LoggerMessage(EventId = 3, Level = LogLevel.Error,
        Message = "Weekly AI queue iteration failed; no prompt or user-authored content was logged.")]
    private static partial void LogProcessingFailure(ILogger logger, Exception exception);
}
