using System.Text.Json;
using Microsoft.Extensions.Logging;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class MarketDataJobService(
    ITradingCoachDbContext db, ICurrentUser currentUser, IClock clock,
    MarketDataRuntimeSettings settings) : IMarketDataJobService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<MarketDataJobModel> QueueBackfillAsync(MarketDataBackfillRequest request, CancellationToken cancellationToken)
    {
        MarketInstrumentCatalogService.EnsureEnabled(settings);
        _ = MarketInstrumentCatalogService.NormalizeRoot(request.RootSymbol);
        if (request.To <= request.From) throw new MarketDataException("MARKET_DATA_INVALID_RANGE", "The backfill range is invalid.", MarketDataErrorKind.Validation);
        if (request.To - request.From > TimeSpan.FromDays(settings.MaximumBackfillDaysPerRequest))
            throw new MarketDataException("MARKET_DATA_RANGE_TOO_LARGE", "The requested market-data range exceeds the configured limit.", MarketDataErrorKind.Validation);
        return await Add(MarketDataJobType.HistoricalBackfill, request, currentUser.UserId, cancellationToken);
    }

    public Task<MarketDataJobModel> QueueCatalogSyncAsync(CancellationToken cancellationToken)
    {
        MarketInstrumentCatalogService.EnsureEnabled(settings);
        return Add(MarketDataJobType.SynchronizeCatalog,
            new InstrumentCatalogSyncRequest(["NQ", "ES", "YM"], clock.UtcNow), currentUser.UserId, cancellationToken);
    }

    public async Task<MarketDataJobModel?> QueueGapRepairAsync(Guid gapId, CancellationToken cancellationToken)
    {
        MarketInstrumentCatalogService.EnsureEnabled(settings);
        if (await db.FindMarketDataGapAsync(gapId, false, cancellationToken) is null) return null;
        return await Add(MarketDataJobType.RepairGap, new GapRepairJobRequest(gapId), currentUser.UserId, cancellationToken);
    }

    public Task<MarketDataJobModel> QueueSyntheticFixtureAsync(CancellationToken cancellationToken)
    {
        if (!settings.SyntheticFixtureEnabled) throw new MarketDataException("MARKET_DATA_SYNTHETIC_DISABLED",
            "Synthetic market-data loading is disabled.", MarketDataErrorKind.ServiceUnavailable);
        return Add(MarketDataJobType.LoadSyntheticFixture, new SyntheticFixtureJobRequest(), currentUser.UserId, cancellationToken);
    }

    public async Task<MarketDataJobModel?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var value = await db.FindMarketDataJobAsync(id, false, cancellationToken);
        return value is null ? null : Map(value);
    }

    private async Task<MarketDataJobModel> Add<T>(MarketDataJobType type, T request, Guid userId, CancellationToken token)
    {
        var value = new MarketDataJob(type, JsonSerializer.Serialize(request, JsonOptions), userId,
            clock.UtcNow, settings.MaxJobAttempts, clock.UtcNow);
        db.AddMarketDataJob(value); await db.SaveChangesAsync(token); return Map(value);
    }
    internal static MarketDataJobModel Map(MarketDataJob value) => new(value.Id, value.JobType, value.Status,
        value.IngestionRunId, value.AttemptCount, value.ProcessedCount, value.TotalCount,
        value.ErrorCode, value.SafeFailureReason, value.CreatedAt, value.CompletedAt);
    internal sealed record GapRepairJobRequest(Guid GapId);
    internal sealed record SyntheticFixtureJobRequest;
}

public sealed partial class MarketDataJobProcessor(
    ITradingCoachDbContext db,
    IMarketInstrumentCatalogService catalog,
    IMarketDataBackfillService backfill,
    ISyntheticMarketDataFixtureService syntheticFixture,
    IClock clock,
    MarketDataRuntimeSettings settings,
    ILogger<MarketDataJobProcessor> logger) : IMarketDataJobProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public async Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken)
    {
        var job = await db.ClaimNextMarketDataJobAsync(workerId, clock.UtcNow,
            settings.JobLeaseDuration, cancellationToken);
        if (job is null) return false;
        LogClaimed(logger, job.Id, job.JobType, job.AttemptCount);
        try
        {
            switch (job.JobType)
            {
                case MarketDataJobType.SynchronizeCatalog:
                    await catalog.SynchronizeAsync(Deserialize<InstrumentCatalogSyncRequest>(job.RequestJson), cancellationToken);
                    break;
                case MarketDataJobType.HistoricalBackfill:
                    var result = await backfill.BackfillAsync(Deserialize<MarketDataBackfillRequest>(job.RequestJson),
                        job.RequestedByUserId, cancellationToken);
                    job.LinkIngestion(result.IngestionRunId, result.ProviderRecords, clock.UtcNow);
                    job.ReportProgress(result.ProviderRecords, result.ProviderRecords, clock.UtcNow);
                    break;
                case MarketDataJobType.RepairGap:
                    await backfill.RepairGapAsync(Deserialize<MarketDataJobService.GapRepairJobRequest>(job.RequestJson).GapId,
                        job.RequestedByUserId, cancellationToken);
                    break;
                case MarketDataJobType.LoadSyntheticFixture:
                    var fixture = await syntheticFixture.LoadAsync(job.RequestedByUserId, cancellationToken);
                    job.LinkIngestion(fixture.IngestionRunId, fixture.ProviderRecords, clock.UtcNow);
                    job.ReportProgress(fixture.ProviderRecords, fixture.ProviderRecords, clock.UtcNow);
                    break;
                default: throw new MarketDataException("MARKET_DATA_JOB_INVALID", "The market-data job type is unsupported.", MarketDataErrorKind.PermanentProvider);
            }
            job.Complete(clock.UtcNow); await db.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            var market = exception as MarketDataException;
            var code = market?.ErrorCode ?? "MARKET_DATA_JOB_FAILED";
            var reason = market?.Message ?? "The market-data job could not be completed safely.";
            if (market?.IsTransient == true && job.AttemptCount < job.MaxAttempts)
                job.ScheduleRetry(code, reason, clock.UtcNow.Add(market.RetryAfter ?? Backoff(job.AttemptCount)), clock.UtcNow);
            else job.Fail(code, reason, clock.UtcNow);
            await db.SaveChangesAsync(CancellationToken.None);
            LogFailed(logger, exception, job.Id, code);
        }
        return true;
    }
    private static T Deserialize<T>(string value) => JsonSerializer.Deserialize<T>(value, JsonOptions)
        ?? throw new MarketDataException("MARKET_DATA_JOB_INVALID", "The market-data job payload is invalid.", MarketDataErrorKind.PermanentProvider);
    private static TimeSpan Backoff(int attempt) => TimeSpan.FromSeconds(Math.Min(300, Math.Pow(2, attempt) + attempt * 0.137));
    [LoggerMessage(EventId = 3101, Level = LogLevel.Information, Message = "Claimed market-data job {JobId} ({JobType}), attempt {Attempt}.")]
    private static partial void LogClaimed(ILogger logger, Guid jobId, MarketDataJobType jobType, int attempt);
    [LoggerMessage(EventId = 3102, Level = LogLevel.Warning, Message = "Market-data job {JobId} failed with {ErrorCode}.")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid jobId, string errorCode);
}
