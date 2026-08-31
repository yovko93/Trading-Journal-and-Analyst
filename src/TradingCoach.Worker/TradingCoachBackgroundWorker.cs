using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Application.Abstractions;

namespace TradingCoach.Worker;

public sealed partial class TradingCoachBackgroundWorker(
    IServiceScopeFactory scopeFactory,
    WeeklyReviewAiRuntimeSettings aiSettings,
    IctMarketAiRuntimeSettings marketAiSettings,
    AutomationRuntimeSettings automationSettings,
    MarketDataRuntimeSettings marketDataSettings,
    LiveMarketDataRuntimeSettings liveMarketDataSettings,
    IctEngineConfiguration ictSettings,
    ILogger<TradingCoachBackgroundWorker> logger) : BackgroundService
{
    private readonly string _workerId = $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger, _workerId, automationSettings.Enabled, aiSettings.Enabled);
        try
        {
            await Task.WhenAll(SchedulerLoopAsync(stoppingToken),
                ScheduledJobLoopAsync(stoppingToken), AiLoopAsync(stoppingToken),
                MarketDataLoopAsync(stoppingToken), IctAnalysisLoopAsync(stoppingToken),
                MarketAiLoopAsync(stoppingToken), LiveMarketDataLoopAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally { LogStopped(logger, _workerId); }
    }

    private async Task SchedulerLoopAsync(CancellationToken token)
    {
        if (!automationSettings.Enabled) { await WaitUntilCancelledAsync(token); return; }
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var count = await scope.ServiceProvider.GetRequiredService<IWeeklyAutomationScheduler>()
                    .ScheduleDueRunsAsync(DateTimeOffset.UtcNow, token);
                if (count > 0) LogScheduled(logger, count);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception exception) { LogSchedulerFailure(logger, exception); }
            await Task.Delay(automationSettings.SchedulerPollInterval, token);
        }
    }

    private async Task ScheduledJobLoopAsync(CancellationToken token)
    {
        if (!automationSettings.Enabled) { await WaitUntilCancelledAsync(token); return; }
        while (!token.IsCancellationRequested)
        {
            var processed = false;
            try
            {
                using var scope = scopeFactory.CreateScope();
                processed = await scope.ServiceProvider.GetRequiredService<IScheduledJobProcessor>()
                    .ProcessNextAsync(_workerId, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception exception) { LogJobFailure(logger, exception); }
            if (!processed) await Task.Delay(automationSettings.JobPollInterval, token);
        }
    }

    private async Task AiLoopAsync(CancellationToken token)
    {
        if (!aiSettings.Enabled) { await WaitUntilCancelledAsync(token); return; }
        while (!token.IsCancellationRequested)
        {
            var processed = false;
            try
            {
                using var scope = scopeFactory.CreateScope();
                processed = await scope.ServiceProvider.GetRequiredService<IWeeklyReviewAiJobProcessor>()
                    .ProcessNextAsync(_workerId, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception exception) { LogAiFailure(logger, exception); }
            if (!processed) await Task.Delay(aiSettings.PollInterval, token);
        }
    }

    private async Task MarketDataLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var processed = false;
            try
            {
                using var scope = scopeFactory.CreateScope();
                processed = await scope.ServiceProvider.GetRequiredService<IMarketDataJobProcessor>()
                    .ProcessNextAsync(_workerId, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception exception) { LogMarketDataFailure(logger, exception); }
            if (!processed) await Task.Delay(marketDataSettings.JobPollInterval, token);
        }
    }

    private async Task IctAnalysisLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var processed = false;
            try
            {
                using var scope = scopeFactory.CreateScope();
                processed = await scope.ServiceProvider.GetRequiredService<IIctAnalysisJobProcessor>()
                    .ProcessNextAsync(_workerId, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception exception) { LogIctFailure(logger, exception); }
            if (!processed) await Task.Delay(ictSettings.WorkerPollInterval, token);
        }
    }

    private async Task MarketAiLoopAsync(CancellationToken token)
    {
        if (!marketAiSettings.Enabled || !marketAiSettings.MarketDataAiUseApproved)
        { await WaitUntilCancelledAsync(token); return; }
        while (!token.IsCancellationRequested)
        {
            var processed = false;
            try
            {
                using var scope = scopeFactory.CreateScope();
                processed = await scope.ServiceProvider.GetRequiredService<IIctMarketAiJobProcessor>()
                    .ProcessNextAsync(_workerId, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception exception) { LogMarketAiFailure(logger, exception); }
            if (!processed) await Task.Delay(marketAiSettings.PollInterval, token);
        }
    }

    private async Task LiveMarketDataLoopAsync(CancellationToken token)
    {
        if (!liveMarketDataSettings.Enabled) { await WaitUntilCancelledAsync(token); return; }
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ILiveMarketDataPipeline>()
                    .RunAsync(_workerId, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception exception) { LogLiveMarketDataFailure(logger, exception); }
            if (!token.IsCancellationRequested)
                await Task.Delay(liveMarketDataSettings.StandbyPollInterval, token);
        }
    }

    private static async Task WaitUntilCancelledAsync(CancellationToken token)
    {
        try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information,
        Message = "TradingCoach Worker {WorkerId} started. Automation enabled: {AutomationEnabled}; AI queue enabled: {AiEnabled}.")]
    private static partial void LogStarted(ILogger logger, string workerId, bool automationEnabled, bool aiEnabled);
    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "TradingCoach Worker {WorkerId} stopped.")]
    private static partial void LogStopped(ILogger logger, string workerId);
    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "Weekly AI queue iteration failed; sensitive content was not logged.")]
    private static partial void LogAiFailure(ILogger logger, Exception exception);
    [LoggerMessage(EventId = 4, Level = LogLevel.Error, Message = "Scheduled job iteration failed; sensitive content was not logged.")]
    private static partial void LogJobFailure(ILogger logger, Exception exception);
    [LoggerMessage(EventId = 5, Level = LogLevel.Error, Message = "Scheduler iteration failed; sensitive content was not logged.")]
    private static partial void LogSchedulerFailure(ILogger logger, Exception exception);
    [LoggerMessage(EventId = 6, Level = LogLevel.Information, Message = "Created {ScheduledJobCount} durable weekly automation jobs.")]
    private static partial void LogScheduled(ILogger logger, int scheduledJobCount);
    [LoggerMessage(EventId = 7, Level = LogLevel.Error, Message = "Market-data job iteration failed; credentials and provider content were not logged.")]
    private static partial void LogMarketDataFailure(ILogger logger, Exception exception);
    [LoggerMessage(EventId = 8, Level = LogLevel.Error, Message = "ICT analysis queue iteration failed; market evidence was not logged.")]
    private static partial void LogIctFailure(ILogger logger, Exception exception);
    [LoggerMessage(EventId = 9, Level = LogLevel.Error,
        Message = "ICT market AI queue iteration failed; market evidence was not logged.")]
    private static partial void LogMarketAiFailure(ILogger logger, Exception exception);
    [LoggerMessage(EventId = 10, Level = LogLevel.Error,
        Message = "Live market-data worker iteration failed; credentials and raw provider content were not logged.")]
    private static partial void LogLiveMarketDataFailure(ILogger logger, Exception exception);
}
