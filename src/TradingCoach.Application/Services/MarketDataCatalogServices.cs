using Microsoft.Extensions.Logging;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

public sealed partial class MarketInstrumentCatalogService(
    ITradingCoachDbContext db,
    IHistoricalMarketDataProvider provider,
    ICmeFuturesSymbolParser parser,
    IClock clock,
    MarketDataRuntimeSettings settings,
    ILogger<MarketInstrumentCatalogService> logger) : IMarketInstrumentCatalogService
{
    public async Task<InstrumentCatalogSyncResult> SynchronizeAsync(
        InstrumentCatalogSyncRequest request, CancellationToken cancellationToken)
    {
        EnsureEnabled(settings);
        var roots = request.RootSymbols.Select(NormalizeRoot).Distinct(StringComparer.Ordinal).ToArray();
        if (roots.Length == 0) throw Validation("MARKET_DATA_INVALID_SYMBOL", "At least one supported root symbol is required.");
        var run = new MarketDataIngestionRun(provider.ProviderName, MarketDataIngestionType.ContractCatalog,
            string.Join(',', roots), null, MarketTimeframe.OneDay, request.AsOf.AddDays(-1), request.AsOf.AddDays(1), null, clock.UtcNow);
        db.AddMarketDataIngestionRun(run); run.Start(clock.UtcNow); await db.SaveChangesAsync(cancellationToken);
        try
        {
            var definitions = await provider.GetInstrumentDefinitionsAsync(new(
                roots.Select(value => $"{value}.FUT").ToArray(), request.AsOf, settings.Dataset), cancellationToken);
            var inserted = 0; var updated = 0; var ignored = 0;
            foreach (var definition in definitions.OrderBy(value => value.RawSymbol, StringComparer.Ordinal))
            {
                if (!IsOutright(definition.InstrumentClass)) { ignored++; continue; }
                var root = NormalizeRoot(definition.RootSymbol);
                var product = await db.FindFuturesProductAsync(root, true, cancellationToken)
                    ?? throw Validation("MARKET_DATA_INVALID_SYMBOL", $"Product {root} is not configured.");
                CmeContractSymbol parsed;
                try { parsed = parser.Parse(definition.RawSymbol, definition.ExpirationAt.Year); }
                catch (DomainValidationException) { ignored++; continue; }
                var existing = await db.FindFuturesContractBySymbolAsync(parsed.Symbol, true, cancellationToken);
                if (existing is null)
                {
                    var contract = new FuturesContract(product.Id, parsed.Symbol, provider.ProviderName,
                        definition.ProviderSymbol, parsed.MonthCode, definition.ExpirationAt.Year,
                        definition.FirstTradeAt, definition.LastTradeAt, definition.ExpirationAt,
                        definition.ProviderInstrumentId, true, definition.ExpirationAt > clock.UtcNow,
                        definition.EffectiveFrom, clock.UtcNow);
                    db.AddFuturesContract(contract);
                    db.AddFuturesContractProviderIdentity(new(contract.Id, provider.ProviderName,
                        definition.ProviderSymbol, definition.ProviderInstrumentId,
                        definition.EffectiveFrom, clock.UtcNow));
                    inserted++;
                }
                else
                {
                    var identityChanged = existing.ProviderInstrumentId != definition.ProviderInstrumentId
                        || !existing.ProviderSymbol.Equals(definition.ProviderSymbol, StringComparison.OrdinalIgnoreCase);
                    if (identityChanged)
                    {
                        foreach (var identity in existing.ProviderIdentities.Where(value => value.EffectiveTo is null))
                            identity.Close(definition.EffectiveFrom);
                        db.AddFuturesContractProviderIdentity(new(existing.Id, provider.ProviderName,
                            definition.ProviderSymbol, definition.ProviderInstrumentId,
                            definition.EffectiveFrom, clock.UtcNow));
                    }
                    existing.UpdateDefinition(definition.ProviderSymbol, definition.ProviderInstrumentId,
                        definition.FirstTradeAt, definition.LastTradeAt, definition.ExpirationAt,
                        definition.ExpirationAt > clock.UtcNow, definition.EffectiveFrom, clock.UtcNow);
                    updated++;
                }
            }
            await db.SaveChangesAsync(cancellationToken);
            run.Complete(definitions.Count, inserted, updated, ignored, ignored, 0,
                definitions.Count == 0 ? null : definitions.Min(value => value.EffectiveFrom),
                definitions.Count == 0 ? null : definitions.Max(value => value.ExpirationAt), null, clock.UtcNow);
            await db.SaveChangesAsync(cancellationToken);
            LogSynchronized(logger, provider.ProviderName, inserted, updated, ignored);
            return new(definitions.Count, inserted, updated, ignored);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            run.Fail(exception is MarketDataException market ? market.ErrorCode : "MARKET_DATA_CATALOG_FAILED",
                exception is MarketDataException ? exception.Message : "The contract catalog could not be synchronized safely.", clock.UtcNow);
            await db.SaveChangesAsync(cancellationToken); throw;
        }
    }

    internal static string NormalizeRoot(string value)
    {
        var root = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (CanonicalFuturesProductCatalog.Find(root) is null)
            throw Validation("MARKET_DATA_INVALID_SYMBOL", $"Market-data symbol '{root}' is unsupported.");
        return root;
    }

    internal static MarketDataException Validation(string code, string message) =>
        new(code, message, MarketDataErrorKind.Validation);
    internal static void EnsureEnabled(MarketDataRuntimeSettings value)
    {
        if (!value.Enabled) throw new MarketDataException("MARKET_DATA_PROVIDER_DISABLED",
            "The historical market-data provider is disabled.", MarketDataErrorKind.ServiceUnavailable);
    }
    private static bool IsOutright(string value) => value.Equals("F", StringComparison.OrdinalIgnoreCase)
        || value.Equals("FUTURE", StringComparison.OrdinalIgnoreCase)
        || value.Equals("FUTURES", StringComparison.OrdinalIgnoreCase);

    [LoggerMessage(EventId = 3001, Level = LogLevel.Information,
        Message = "Market-data catalog synchronized from {Provider}: {Inserted} inserted, {Updated} updated, {Ignored} ignored definitions.")]
    private static partial void LogSynchronized(ILogger logger, string provider, int inserted, int updated, int ignored);
}

public sealed class MarketDataCatalogQueryService(
    ITradingCoachDbContext db, MarketDataRuntimeSettings settings) : IMarketDataCatalogQueryService
{
    public async Task<IReadOnlyList<FuturesProductModel>> GetProductsAsync(CancellationToken cancellationToken) =>
        (await db.ListFuturesProductsAsync(cancellationToken)).Select(Map).ToArray();

    public async Task<IReadOnlyList<FuturesContractModel>> GetContractsAsync(string rootSymbol,
        DateTimeOffset? expirationFrom, DateTimeOffset? expirationTo, bool activeOnly, CancellationToken cancellationToken)
    {
        var product = await Product(rootSymbol, cancellationToken);
        return (await db.ListFuturesContractsAsync(product.Id, expirationFrom, expirationTo, activeOnly, false, cancellationToken))
            .Select(value => Map(value, product.RootSymbol)).ToArray();
    }

    public async Task<ResolvedContractModel?> GetCurrentContractAsync(string rootSymbol,
        FuturesRollRule rule, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var product = await Product(rootSymbol, cancellationToken);
        var contracts = await db.ListFuturesContractsAsync(product.Id, null, null, false, false, cancellationToken);
        if (contracts.Count == 0) return null;
        var rolls = await db.ListFuturesContractRollsAsync(product.Id, rule, null, at.AddYears(1), cancellationToken);
        var (contract, usedRule, fallback) = Resolve(contracts, rolls, rule, at);
        var ordered = contracts.OrderBy(value => value.ExpirationAt).ToArray();
        var index = Array.FindIndex(ordered, value => value.Id == contract.Id);
        return new(Map(contract, product.RootSymbol), rule, usedRule, fallback,
            index > 0 ? ordered[index - 1].Symbol : null, index >= 0 && index + 1 < ordered.Length ? ordered[index + 1].Symbol : null);
    }

    public async Task<IReadOnlyList<MarketDataIngestionModel>> GetIngestionsAsync(int limit,
        CancellationToken cancellationToken) => (await db.ListMarketDataIngestionRunsAsync(Math.Clamp(limit, 1, 100), cancellationToken))
        .Select(value => new MarketDataIngestionModel(value.Id, value.Provider, value.Type, value.RootSymbol,
            value.Timeframe, value.Status, value.ProviderRecordCount, value.InsertedCount, value.UpdatedCount,
            value.DuplicateCount, value.RejectedCount, value.GapCount, value.ErrorCode, value.SafeFailureReason,
            value.StartedAt, value.CompletedAt)).ToArray();

    public async Task<IReadOnlyList<MarketDataGapModel>> GetGapsAsync(MarketDataGapStatus? status,
        int limit, CancellationToken cancellationToken) => (await db.ListMarketDataGapsAsync(status,
            Math.Clamp(limit, 1, 100), cancellationToken)).Select(value => new MarketDataGapModel(value.Id,
            value.FuturesContract!.FuturesProduct!.RootSymbol, value.FuturesContract.Symbol, value.Timeframe,
            value.FromUtc, value.ToUtc, value.ExpectedMissingBars, value.Status, value.DetectedAt, value.ResolvedAt)).ToArray();

    public async Task<MarketDataDiagnosticsModel> GetDiagnosticsAsync(CancellationToken cancellationToken)
    {
        var latest = new Dictionary<string, DateTimeOffset?>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in new[] { "NQ", "ES", "YM" })
            latest[root] = await db.GetLatestMarketBarTimeAsync(root, cancellationToken);
        var ingestions = await db.ListMarketDataIngestionRunsAsync(100, cancellationToken);
        var gaps = await db.ListMarketDataGapsAsync(MarketDataGapStatus.Open, 100, cancellationToken);
        return new(settings.Enabled, settings.ProviderName, settings.Dataset, latest,
            ingestions.Where(value => value.Status is MarketDataIngestionStatus.Completed or MarketDataIngestionStatus.CompletedWithWarnings)
                .MaxBy(value => value.CompletedAt)?.CompletedAt,
            gaps.Count, await db.CountMarketBarsByQualityAsync(MarketDataQualityStatus.Suspect, cancellationToken),
            await db.CountMarketBarsByQualityAsync(MarketDataQualityStatus.Invalid, cancellationToken),
            ingestions.Where(value => value.Type == MarketDataIngestionType.ContractCatalog)
                .MaxBy(value => value.CompletedAt)?.CompletedAt);
    }

    internal static (FuturesContract Contract, FuturesRollRule RuleUsed, bool Fallback) Resolve(
        IReadOnlyList<FuturesContract> contracts, IReadOnlyList<FuturesContractRoll> rolls,
        FuturesRollRule requestedRule, DateTimeOffset at)
    {
        var selectedRoll = rolls.Where(value => value.RollRule == requestedRule && value.EffectiveAt <= at)
            .OrderByDescending(value => value.EffectiveAt).FirstOrDefault();
        if (selectedRoll is not null)
            return (contracts.Single(value => value.Id == selectedRoll.ToContractId), requestedRule, false);
        var futureRoll = rolls.Where(value => value.RollRule == requestedRule && value.EffectiveAt > at)
            .OrderBy(value => value.EffectiveAt).FirstOrDefault();
        if (futureRoll is not null)
            return (contracts.Single(value => value.Id == futureRoll.FromContractId), requestedRule, false);
        var calendar = contracts.Where(value => value.ExpirationAt >= at).OrderBy(value => value.ExpirationAt).FirstOrDefault()
            ?? contracts.OrderByDescending(value => value.ExpirationAt).First();
        return (calendar, FuturesRollRule.Calendar, requestedRule != FuturesRollRule.Calendar);
    }

    private async Task<FuturesProduct> Product(string rootSymbol, CancellationToken token) =>
        await db.FindFuturesProductAsync(MarketInstrumentCatalogService.NormalizeRoot(rootSymbol), false, token)
        ?? throw MarketInstrumentCatalogService.Validation("MARKET_DATA_INVALID_SYMBOL", "The market-data product was not found.");
    private static FuturesProductModel Map(FuturesProduct value) => new(value.Id, value.RootSymbol, value.Name,
        value.Exchange, value.Currency, value.TickSize, value.TickValue, value.PointValue, value.IsActive);
    private static FuturesContractModel Map(FuturesContract value, string root) => new(value.Id, root,
        value.Symbol, value.ProviderSymbol, value.ExpirationAt, value.ProviderInstrumentId, value.IsActive);
}
