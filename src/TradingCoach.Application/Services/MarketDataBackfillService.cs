using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class MarketDataBackfillService(
    ITradingCoachDbContext db,
    IHistoricalMarketDataProvider provider,
    IMarketBarValidator validator,
    IMarketDataGapDetector gapDetector,
    IIctAnalysisStalenessService ictStaleness,
    IClock clock,
    MarketDataRuntimeSettings settings) : IMarketDataBackfillService
{
    public async Task<MarketDataBackfillResult> BackfillAsync(MarketDataBackfillRequest request,
        Guid? requestedByUserId, CancellationToken cancellationToken)
    {
        MarketInstrumentCatalogService.EnsureEnabled(settings);
        var root = MarketInstrumentCatalogService.NormalizeRoot(request.RootSymbol);
        if (request.To <= request.From) throw Validation("MARKET_DATA_INVALID_RANGE", "The backfill range is invalid.");
        if (request.To - request.From > TimeSpan.FromDays(settings.MaximumBackfillDaysPerRequest))
            throw Validation("MARKET_DATA_RANGE_TOO_LARGE", "The requested market-data range exceeds the configured limit.");
        if (!Enum.IsDefined(request.Timeframe)) throw Validation("MARKET_DATA_INVALID_TIMEFRAME", "The market-data timeframe is invalid.");
        if (request.ContractSelection == FuturesContractSelection.ExplicitContract && string.IsNullOrWhiteSpace(request.ExplicitContract))
            throw Validation("MARKET_DATA_INVALID_SYMBOL", "An explicit contract symbol is required.");

        var product = await db.FindFuturesProductAsync(root, false, cancellationToken)
            ?? throw Validation("MARKET_DATA_NOT_AVAILABLE", "The canonical futures product is unavailable.");
        var persistedTimeframe = BaseTimeframe(request.Timeframe);
        var run = new MarketDataIngestionRun(provider.ProviderName, MarketDataIngestionType.HistoricalBackfill,
            root, null, persistedTimeframe, request.From, request.To, requestedByUserId, clock.UtcNow);
        db.AddMarketDataIngestionRun(run); run.Start(clock.UtcNow); await db.SaveChangesAsync(cancellationToken);
        var providerCount = 0; var inserted = 0; var updated = 0; var duplicates = 0; var rejected = 0;
        string? providerRequestId = null; DateTimeOffset? effectiveFrom = null; DateTimeOffset? effectiveTo = null;
        var touchedContracts = new HashSet<Guid>();
        try
        {
            foreach (var chunk in Chunks(request.From, request.To, persistedTimeframe))
            {
                var (symbol, stype) = await ResolveProviderSymbolAsync(product, request, chunk.From, cancellationToken);
                var seen = new Dictionary<(string Symbol, DateTimeOffset Open), MarketBarRecord>();
                await foreach (var record in provider.GetBarsAsync(new(symbol, chunk.From, chunk.To,
                                   persistedTimeframe, stype, settings.Dataset, settings.MaximumBarsPerRequest), cancellationToken))
                {
                    providerCount++; providerRequestId ??= record.ProviderRequestId;
                    var actualSymbol = string.IsNullOrWhiteSpace(record.ContractSymbol) ? symbol : record.ContractSymbol;
                    var key = (actualSymbol.ToUpperInvariant(), record.OpenTimeUtc.ToUniversalTime());
                    if (seen.TryGetValue(key, out var duplicateRecord))
                    {
                        if (Same(duplicateRecord, record)) duplicates++; else rejected++;
                        continue;
                    }
                    seen[key] = record;
                }
                foreach (var record in seen.Values.OrderBy(value => value.OpenTimeUtc))
                {
                    var contractSymbol = string.IsNullOrWhiteSpace(record.ContractSymbol) ? symbol : record.ContractSymbol;
                    var contract = await db.FindFuturesContractBySymbolAsync(contractSymbol, false, cancellationToken);
                    if (contract is null || contract.FuturesProductId != product.Id) { rejected++; continue; }
                    touchedContracts.Add(contract.Id);
                    var quality = validator.Validate(record, product.TickSize);
                    if (!quality.IsUsable) rejected++;
                    var existing = await db.FindMarketBarAsync(contract.Id, persistedTimeframe,
                        record.OpenTimeUtc, true, cancellationToken);
                    if (existing is null)
                    {
                        var bar = new MarketBar(product.Id, contract.Id, persistedTimeframe, record.OpenTimeUtc,
                            record.CloseTimeUtc, record.Open, record.High, record.Low, record.Close, record.Volume,
                            provider.ProviderName, settings.Dataset, record.ProviderInstrumentId, quality.Status,
                            run.Id, record.ProviderUpdatedAt, clock.UtcNow);
                        if (await db.TryAddMarketBarAsync(bar, cancellationToken)) inserted++;
                        else duplicates++;
                    }
                    else if (existing.HasSameValues(record.CloseTimeUtc, record.Open, record.High,
                                 record.Low, record.Close, record.Volume, quality.Status)) duplicates++;
                    else
                    {
                        db.AddMarketBarRevision(new(existing, run.Id, clock.UtcNow));
                        existing.Revise(record.CloseTimeUtc, record.Open, record.High, record.Low,
                            record.Close, record.Volume, quality.Status, run.Id, record.ProviderUpdatedAt, clock.UtcNow);
                        await ictStaleness.MarkOverlappingRunsStaleAsync(existing, clock.UtcNow, cancellationToken);
                        await db.SaveChangesAsync(cancellationToken); updated++;
                    }
                    effectiveFrom = effectiveFrom is null || record.OpenTimeUtc < effectiveFrom ? record.OpenTimeUtc : effectiveFrom;
                    effectiveTo = effectiveTo is null || record.CloseTimeUtc > effectiveTo ? record.CloseTimeUtc : effectiveTo;
                }
            }

            var gapCount = persistedTimeframe is MarketTimeframe.OneMinute or MarketTimeframe.OneSecond
                ? await DetectAndPersistGapsAsync(product, touchedContracts, persistedTimeframe,
                    request.From, request.To, cancellationToken) : 0;
            run.Complete(providerCount, inserted, updated, duplicates, rejected, gapCount,
                effectiveFrom, effectiveTo, providerRequestId, clock.UtcNow);
            await db.SaveChangesAsync(cancellationToken);
            return new(run.Id, providerCount, inserted, updated, duplicates, rejected, gapCount,
                rejected > 0 || gapCount > 0);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            run.Fail(exception is MarketDataException market ? market.ErrorCode : "MARKET_DATA_BACKFILL_FAILED",
                exception is MarketDataException ? exception.Message : "The historical backfill could not be completed safely.", clock.UtcNow);
            await db.SaveChangesAsync(CancellationToken.None); throw;
        }
    }

    public async Task<MarketDataGapRepairResult> RepairGapAsync(Guid gapId, Guid? requestedByUserId,
        CancellationToken cancellationToken)
    {
        var gap = await db.FindMarketDataGapAsync(gapId, true, cancellationToken)
            ?? throw new MarketDataException("MARKET_DATA_GAP_NOT_FOUND", "The market-data gap was not found.", MarketDataErrorKind.NotFound);
        if (gap.Status != MarketDataGapStatus.Open)
            throw new MarketDataException("MARKET_DATA_GAP_NOT_OPEN", "Only an open market-data gap can be repaired.", MarketDataErrorKind.Conflict);
        gap.BeginRepair(); await db.SaveChangesAsync(cancellationToken);
        var contract = gap.FuturesContract!;
        var result = await BackfillAsync(new(contract.FuturesProduct!.RootSymbol, gap.FromUtc, gap.ToUtc,
            gap.Timeframe, FuturesContractSelection.ExplicitContract, true, contract.Symbol), requestedByUserId, cancellationToken);
        var bars = await db.ListMarketBarsAsync(null, contract.Id, gap.Timeframe, gap.FromUtc, gap.ToUtc,
            settings.MaximumBarsPerRequest, cancellationToken);
        var overrides = await Overrides(contract.FuturesProduct.RootSymbol, gap.FromUtc, gap.ToUtc, cancellationToken);
        var remaining = gapDetector.Detect(new(contract.Id, contract.FuturesProduct.RootSymbol, gap.Timeframe,
            gap.FromUtc, gap.ToUtc, bars.Select(value => value.OpenTimeUtc).ToArray(), overrides));
        if (remaining.Count == 0) gap.Resolve(clock.UtcNow); else gap.RepairIncomplete();
        await db.SaveChangesAsync(cancellationToken);
        return new(gap.Id, remaining.Count == 0, result.Inserted, remaining.Sum(value => value.ExpectedMissingBars));
    }

    private async Task<(string Symbol, string Stype)> ResolveProviderSymbolAsync(FuturesProduct product,
        MarketDataBackfillRequest request, DateTimeOffset at, CancellationToken token)
    {
        if (request.ContractSelection == FuturesContractSelection.ProviderContinuous)
            return (new ContinuousContractReference(product.RootSymbol, request.RollRule, 0).ProviderSymbol, "continuous");
        if (request.ContractSelection == FuturesContractSelection.ExplicitContract)
        {
            var contract = await db.FindFuturesContractBySymbolAsync(request.ExplicitContract!, false, token);
            if (contract is null || contract.FuturesProductId != product.Id)
                throw Validation("MARKET_DATA_INVALID_SYMBOL", "The explicit futures contract was not found.");
            return (contract.ProviderSymbol, "raw_symbol");
        }
        var contracts = await db.ListFuturesContractsAsync(product.Id, null, null, false, false, token);
        if (contracts.Count == 0) throw Validation("MARKET_DATA_NOT_AVAILABLE", "No futures contracts are available for this product.");
        var desiredRule = request.ContractSelection == FuturesContractSelection.CalendarFrontMonth
            ? FuturesRollRule.Calendar : FuturesRollRule.Volume;
        var rolls = await db.ListFuturesContractRollsAsync(product.Id, desiredRule, null, at.AddYears(1), token);
        var (resolved, _, _) = MarketDataCatalogQueryService.Resolve(contracts, rolls, desiredRule, at);
        return (resolved.ProviderSymbol, "raw_symbol");
    }

    private async Task<int> DetectAndPersistGapsAsync(FuturesProduct product, IReadOnlyCollection<Guid> contractIds,
        MarketTimeframe timeframe, DateTimeOffset from, DateTimeOffset to, CancellationToken token)
    {
        var count = 0; var overrides = await Overrides(product.RootSymbol, from, to, token);
        foreach (var contractId in contractIds)
        {
            var bars = await db.ListMarketBarsAsync(null, contractId, timeframe, from, to,
                settings.MaximumBarsPerRequest, token);
            foreach (var candidate in gapDetector.Detect(new(contractId, product.RootSymbol, timeframe,
                         from, to, bars.Select(value => value.OpenTimeUtc).ToArray(), overrides)))
            {
                if (await db.MarketDataGapExistsAsync(contractId, timeframe, candidate.FromUtc, candidate.ToUtc, token)) continue;
                db.AddMarketDataGap(new(contractId, timeframe, candidate.FromUtc, candidate.ToUtc,
                    candidate.ExpectedMissingBars, clock.UtcNow)); count++;
            }
        }
        return count;
    }

    private async Task<IReadOnlyCollection<MarketCalendarOverrideValue>> Overrides(string root,
        DateTimeOffset from, DateTimeOffset to, CancellationToken token) =>
        (await db.ListMarketCalendarOverridesAsync(root, DateOnly.FromDateTime(from.UtcDateTime).AddDays(-2),
            DateOnly.FromDateTime(to.UtcDateTime).AddDays(2), token)).Select(value =>
            new MarketCalendarOverrideValue(value.Product, value.Date, value.Type,
                value.OpenLocal, value.CloseLocal, value.TimeZoneId)).ToArray();

    private IEnumerable<(DateTimeOffset From, DateTimeOffset To)> Chunks(
        DateTimeOffset from, DateTimeOffset to, MarketTimeframe timeframe)
    {
        var byBars = TimeSpan.FromSeconds((long)settings.MaximumBarsPerRequest * (int)timeframe);
        var duration = byBars < TimeSpan.FromDays(settings.MaximumBackfillDaysPerRequest)
            ? byBars : TimeSpan.FromDays(settings.MaximumBackfillDaysPerRequest);
        for (var start = from.ToUniversalTime(); start < to.ToUniversalTime(); start += duration)
            yield return (start, start + duration < to ? start + duration : to.ToUniversalTime());
    }

    private static MarketTimeframe BaseTimeframe(MarketTimeframe value) => value switch
    {
        MarketTimeframe.TwoMinutes or MarketTimeframe.FiveMinutes or MarketTimeframe.FifteenMinutes or MarketTimeframe.OneHour
            or MarketTimeframe.FourHours or MarketTimeframe.OneWeek => MarketTimeframe.OneMinute,
        _ => value,
    };
    private static bool Same(MarketBarRecord left, MarketBarRecord right) => left.CloseTimeUtc == right.CloseTimeUtc
        && left.Open == right.Open && left.High == right.High && left.Low == right.Low
        && left.Close == right.Close && left.Volume == right.Volume;
    private static MarketDataException Validation(string code, string message) =>
        new(code, message, MarketDataErrorKind.Validation);
}
