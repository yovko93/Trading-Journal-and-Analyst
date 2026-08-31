using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class MarketBarQueryService(
    ITradingCoachDbContext db,
    IMarketBarAggregator aggregator,
    MarketDataRuntimeSettings settings) : IMarketBarQueryService
{
    public async Task<IReadOnlyList<MarketBarDto>> GetBarsAsync(MarketBarQuery query,
        CancellationToken cancellationToken)
    {
        if (query.To <= query.From) throw MarketInstrumentCatalogService.Validation("MARKET_DATA_INVALID_RANGE", "The bar range is invalid.");
        var limit = Math.Clamp(query.Limit, 1, settings.MaximumReturnedBars);
        var explicitContract = await db.FindFuturesContractBySymbolAsync(query.Symbol.Trim().ToUpperInvariant(), false, cancellationToken);
        FuturesProduct product;
        IReadOnlyList<FuturesContract> contracts;
        IReadOnlyList<FuturesContractRoll> rolls = [];
        if (explicitContract is not null)
        {
            product = explicitContract.FuturesProduct!; contracts = [explicitContract];
        }
        else
        {
            var root = MarketInstrumentCatalogService.NormalizeRoot(query.Symbol);
            product = await db.FindFuturesProductAsync(root, false, cancellationToken)
                ?? throw MarketInstrumentCatalogService.Validation("MARKET_DATA_NOT_AVAILABLE", "The market-data product was not found.");
            contracts = await db.ListFuturesContractsAsync(product.Id, query.From, query.To, false, false, cancellationToken);
            // Include the most recent roll before the requested window so the first
            // returned bar resolves to the contract that was already active at From.
            rolls = await db.ListFuturesContractRollsAsync(product.Id, query.RollRule, null, query.To, cancellationToken);
        }
        if (contracts.Count == 0) return [];

        var storedTimeframe = query.Timeframe is MarketTimeframe.TwoMinutes or MarketTimeframe.FiveMinutes or MarketTimeframe.FifteenMinutes
            or MarketTimeframe.OneHour or MarketTimeframe.FourHours ? MarketTimeframe.OneMinute : query.Timeframe;
        var maximumRange = TimeSpan.FromSeconds((long)settings.MaximumBarsPerRequest * (int)storedTimeframe);
        if (query.To - query.From > maximumRange)
            throw MarketInstrumentCatalogService.Validation("MARKET_DATA_RANGE_TOO_LARGE",
                "The market-data query range exceeds the configured limit for this timeframe.");
        var fetchLimit = Math.Min(settings.MaximumBarsPerRequest, limit * Math.Max(1, (int)query.Timeframe / (int)storedTimeframe) + 10);
        var stored = await db.ListMarketBarsAsync(product.Id, explicitContract?.Id, storedTimeframe,
            query.From, query.To, fetchLimit, cancellationToken);
        var selected = explicitContract is not null ? stored : stored.Where(bar =>
        {
            var (contract, _, _) = MarketDataCatalogQueryService.Resolve(contracts, rolls, query.RollRule, bar.OpenTimeUtc);
            return bar.FuturesContractId == contract.Id;
        }).ToArray();
        var values = selected.Where(value => value.QualityStatus != MarketDataQualityStatus.Invalid)
            .Select(value => new MarketBarValue(value.FuturesProductId, value.FuturesContractId,
                value.FuturesContract!.Symbol, value.Timeframe, value.OpenTimeUtc, value.CloseTimeUtc,
                value.Open, value.High, value.Low, value.Close, value.Volume, value.QualityStatus)).ToArray();
        var storedIds = selected.ToDictionary(value => (value.FuturesContractId, value.Timeframe, value.OpenTimeUtc),
            value => value.Id);
        IReadOnlyList<MarketBarValue> final = values;
        if (storedTimeframe != query.Timeframe)
        {
            var derived = new List<MarketBarValue>();
            foreach (var group in values.GroupBy(value => value.FuturesContractId))
                derived.AddRange(aggregator.Aggregate(group.ToArray(), query.Timeframe,
                    new(query.Alignment ?? CandleAlignmentProfile.NewYorkAnalytical)));
            final = derived.OrderBy(value => value.OpenTimeUtc).ToArray();
        }
        string? previous = null;
        return final.OrderBy(value => value.OpenTimeUtc).ThenBy(value => value.ContractSymbol, StringComparer.Ordinal)
            .Take(limit).Select(value =>
            {
                var rolled = previous is not null && previous != value.ContractSymbol;
                var id = storedIds.GetValueOrDefault((value.FuturesContractId, value.Timeframe, value.OpenTimeUtc));
                var dto = new MarketBarDto(id, product.RootSymbol, value.ContractSymbol,
                    value.Timeframe, value.OpenTimeUtc, value.CloseTimeUtc, value.Open, value.High,
                    value.Low, value.Close, value.Volume, value.QualityStatus, value.AlignmentProfile,
                    rolled, rolled ? previous : null);
                previous = value.ContractSymbol; return dto;
            }).ToArray();
    }
}
