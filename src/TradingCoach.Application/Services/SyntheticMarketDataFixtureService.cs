using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class SyntheticMarketDataFixtureService(
    ITradingCoachDbContext db, IClock clock, MarketDataRuntimeSettings settings,
    IIctAnalysisStalenessService ictStaleness) : ISyntheticMarketDataFixtureService
{
    private static readonly DateTimeOffset Start = new(2026, 8, 19, 22, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 8, 20, 17, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset RollAt = new(2026, 8, 20, 13, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset IntentionalGap = new(2026, 8, 20, 14, 1, 0, TimeSpan.Zero);

    public async Task<MarketDataBackfillResult> LoadAsync(Guid? requestedByUserId, CancellationToken cancellationToken)
    {
        if (!settings.SyntheticFixtureEnabled) throw new MarketDataException("MARKET_DATA_SYNTHETIC_DISABLED",
            "Synthetic market-data loading is disabled.", MarketDataErrorKind.ServiceUnavailable);
        var run = new MarketDataIngestionRun("SyntheticFixture", MarketDataIngestionType.SyntheticFixture,
            "NQ,ES,YM", null, MarketTimeframe.OneMinute, Start, End, requestedByUserId, clock.UtcNow);
        db.AddMarketDataIngestionRun(run); run.Start(clock.UtcNow); await db.SaveChangesAsync(cancellationToken);
        var inserted = 0; var updated = 0; var duplicates = 0; var providerRecords = 0;
        foreach (var specification in CanonicalFuturesProductCatalog.Products)
        {
            var product = await db.FindFuturesProductAsync(specification.RootSymbol, false, cancellationToken)
                ?? throw new MarketDataException("MARKET_DATA_NOT_AVAILABLE", "Seeded futures products are unavailable.", MarketDataErrorKind.NotFound);
            var previous = await EnsureContract(product, $"{product.RootSymbol}U6", "U", 2026,
                new(2026, 9, 18, 13, 30, 0, TimeSpan.Zero), cancellationToken);
            var next = await EnsureContract(product, $"{product.RootSymbol}Z6", "Z", 2026,
                new(2026, 12, 18, 14, 30, 0, TimeSpan.Zero), cancellationToken);
            var rolls = await db.ListFuturesContractRollsAsync(product.Id, FuturesRollRule.Volume,
                RollAt.AddMinutes(-1), RollAt.AddMinutes(1), cancellationToken);
            if (!rolls.Any(value => value.EffectiveAt == RollAt))
            {
                db.AddFuturesContractRoll(new(product.Id, previous.Id, next.Id, FuturesRollRule.Volume,
                    RollAt, "SyntheticMarketDataFixture", "Deterministic test roll boundary.", clock.UtcNow));
                await db.SaveChangesAsync(cancellationToken);
            }

            var basePrice = product.RootSymbol switch { "NQ" => 25_000m, "ES" => 6_500m, _ => 45_000m };
            var index = 0;
            for (var openTime = Start; openTime < End; openTime = openTime.AddMinutes(1), index++)
            {
                if (product.RootSymbol == "NQ" && openTime == IntentionalGap) continue;
                var contract = openTime < RollAt ? previous : next;
                var rollOffset = openTime < RollAt ? 0m : product.TickSize * 20m;
                var open = basePrice + rollOffset + (index % 40) * product.TickSize;
                var close = open + (index % 2 == 0 ? product.TickSize : -product.TickSize);
                var syntheticIct = SyntheticIctFixtureCatalog.Resolve(product.RootSymbol, openTime,
                    basePrice + rollOffset, product.TickSize);
                if (syntheticIct is not null) { open = syntheticIct.Open; close = syntheticIct.Close; }
                var bar = new MarketBar(product.Id, contract.Id, MarketTimeframe.OneMinute,
                    openTime, openTime.AddMinutes(1), open, syntheticIct?.High ?? Math.Max(open, close) + product.TickSize,
                    syntheticIct?.Low ?? Math.Min(open, close) - product.TickSize, close,
                    syntheticIct?.Volume ?? 100m + index % 17,
                    "SyntheticFixture", "SYNTHETIC-NOT-MARKET-TRUTH", null,
                    MarketDataQualityStatus.Valid, run.Id, openTime.AddMinutes(1), clock.UtcNow);
                providerRecords++;
                var existing = await db.FindMarketBarAsync(contract.Id, MarketTimeframe.OneMinute,
                    openTime, true, cancellationToken);
                if (existing is null)
                {
                    if (await db.TryAddMarketBarAsync(bar, cancellationToken)) inserted++; else duplicates++;
                }
                else if (existing.HasSameValues(bar.CloseTimeUtc, bar.Open, bar.High, bar.Low,
                             bar.Close, bar.Volume, bar.QualityStatus)) duplicates++;
                else if (existing.Provider == "SyntheticFixture"
                         && existing.ProviderDataset == "SYNTHETIC-NOT-MARKET-TRUTH")
                {
                    db.AddMarketBarRevision(new(existing, run.Id, clock.UtcNow));
                    existing.Revise(bar.CloseTimeUtc, bar.Open, bar.High, bar.Low, bar.Close,
                        bar.Volume, bar.QualityStatus, run.Id, bar.ProviderUpdatedAt, clock.UtcNow);
                    await ictStaleness.MarkOverlappingRunsStaleAsync(existing, clock.UtcNow, cancellationToken);
                    await db.SaveChangesAsync(cancellationToken); updated++;
                }
                else duplicates++;
            }
            if (product.RootSymbol == "NQ" && !await db.MarketDataGapExistsAsync(next.Id,
                    MarketTimeframe.OneMinute, IntentionalGap, IntentionalGap.AddMinutes(1), cancellationToken))
            {
                db.AddMarketDataGap(new(next.Id, MarketTimeframe.OneMinute, IntentionalGap,
                    IntentionalGap.AddMinutes(1), 1, clock.UtcNow));
            }
        }
        run.Complete(providerRecords, inserted, updated, duplicates, 0, 1, Start, End,
            "synthetic-market-data-fixture", clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return new(run.Id, providerRecords, inserted, updated, duplicates, 0, 1, true);
    }

    private async Task<FuturesContract> EnsureContract(FuturesProduct product, string symbol,
        string monthCode, int year, DateTimeOffset expiration, CancellationToken token)
    {
        var existing = await db.FindFuturesContractBySymbolAsync(symbol, false, token);
        if (existing is not null) return existing;
        var contract = new FuturesContract(product.Id, symbol, "SyntheticFixture", symbol,
            monthCode, year, Start.AddYears(-1), expiration, expiration, null, true, true,
            Start.AddYears(-1), clock.UtcNow);
        db.AddFuturesContract(contract);
        db.AddFuturesContractProviderIdentity(new(contract.Id, "SyntheticFixture", symbol, null,
            Start.AddYears(-1), clock.UtcNow));
        await db.SaveChangesAsync(token);
        return contract;
    }
}
