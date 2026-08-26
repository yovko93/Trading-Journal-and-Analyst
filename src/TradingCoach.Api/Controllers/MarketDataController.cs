using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Contracts.MarketData;
using DomainFuturesContractSelection = TradingCoach.Domain.Enums.FuturesContractSelection;
using DomainFuturesRollRule = TradingCoach.Domain.Enums.FuturesRollRule;
using DomainMarketDataGapStatus = TradingCoach.Domain.Enums.MarketDataGapStatus;
using DomainMarketTimeframe = TradingCoach.Domain.Enums.MarketTimeframe;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/market-data")]
public sealed class MarketDataController(
    IMarketDataCatalogQueryService catalog,
    IMarketBarQueryService bars,
    IMarketDataJobService jobs) : ControllerBase
{
    [HttpGet("products")]
    public async Task<ActionResult<IReadOnlyList<FuturesProductResponse>>> GetProducts(CancellationToken token) =>
        Ok((await catalog.GetProductsAsync(token)).Select(Map).ToArray());

    [HttpGet("products/{rootSymbol}/contracts")]
    public async Task<ActionResult<IReadOnlyList<FuturesContractResponse>>> GetContracts(string rootSymbol,
        [FromQuery] DateTimeOffset? from = null, [FromQuery] DateTimeOffset? to = null,
        [FromQuery] bool activeOnly = false, CancellationToken token = default) =>
        Ok((await catalog.GetContractsAsync(rootSymbol, from, to, activeOnly, token)).Select(Map).ToArray());

    [HttpGet("products/{rootSymbol}/current-contract")]
    public async Task<ActionResult<CurrentContractResponse>> GetCurrentContract(string rootSymbol,
        [FromQuery] FuturesRollRule rollRule = FuturesRollRule.Volume,
        [FromQuery] DateTimeOffset? at = null, CancellationToken token = default)
    {
        var value = await catalog.GetCurrentContractAsync(rootSymbol, (DomainFuturesRollRule)rollRule,
            at ?? DateTimeOffset.UtcNow, token);
        return value is null ? NotFound() : Ok(new CurrentContractResponse(Map(value.Contract), rollRule,
            (FuturesRollRule)value.RuleUsed, value.UsedFallback, value.PreviousContractSymbol, value.NextContractSymbol));
    }

    [HttpGet("bars")]
    public async Task<ActionResult<IReadOnlyList<MarketBarResponse>>> GetBars(
        [FromQuery] string symbol, [FromQuery] DateTimeOffset from, [FromQuery] DateTimeOffset to,
        [FromQuery] MarketTimeframe timeframe = MarketTimeframe.OneMinute,
        [FromQuery] FuturesRollRule rollRule = FuturesRollRule.Volume,
        [FromQuery] int limit = 1000, CancellationToken token = default) =>
        Ok((await bars.GetBarsAsync(new(symbol, from, to, (DomainMarketTimeframe)timeframe,
            (DomainFuturesRollRule)rollRule, limit), token)).Select(Map).ToArray());

    [HttpPost("backfills")]
    public async Task<ActionResult<MarketDataJobResponse>> Backfill(
        RequestMarketDataBackfill request, CancellationToken token)
    {
        var result = await jobs.QueueBackfillAsync(new(request.Symbol, request.From, request.To,
            (DomainMarketTimeframe)request.Timeframe, (DomainFuturesContractSelection)request.ContractSelection,
            request.ForceRefresh, request.ExplicitContract, (DomainFuturesRollRule)request.RollRule), token);
        return AcceptedAtAction(nameof(GetBackfill), new { id = result.Id }, Map(result));
    }

    [HttpGet("backfills/{id:guid}")]
    public async Task<ActionResult<MarketDataJobResponse>> GetBackfill(Guid id, CancellationToken token)
    {
        var result = await jobs.GetAsync(id, token); return result is null ? NotFound() : Ok(Map(result));
    }

    [HttpGet("ingestions")]
    public async Task<ActionResult<IReadOnlyList<MarketDataIngestionResponse>>> GetIngestions(
        [FromQuery] int limit = 25, CancellationToken token = default) =>
        Ok((await catalog.GetIngestionsAsync(limit, token)).Select(Map).ToArray());

    [HttpGet("gaps")]
    public async Task<ActionResult<IReadOnlyList<MarketDataGapResponse>>> GetGaps(
        [FromQuery] MarketDataGapStatus? status = null, [FromQuery] int limit = 100,
        CancellationToken token = default) => Ok((await catalog.GetGapsAsync(
            status is null ? null : (DomainMarketDataGapStatus)status, limit, token)).Select(Map).ToArray());

    [HttpPost("gaps/{id:guid}/repair")]
    public async Task<ActionResult<MarketDataJobResponse>> RepairGap(Guid id, CancellationToken token)
    {
        var result = await jobs.QueueGapRepairAsync(id, token);
        return result is null ? NotFound() : AcceptedAtAction(nameof(GetBackfill), new { id = result.Id }, Map(result));
    }

    [HttpGet("diagnostics")]
    public async Task<ActionResult<MarketDataDiagnosticsResponse>> GetDiagnostics(CancellationToken token)
    {
        var value = await catalog.GetDiagnosticsAsync(token);
        return Ok(new MarketDataDiagnosticsResponse(value.ProviderEnabled, value.ProviderName, value.Dataset,
            value.LatestBars, value.LatestSuccessfulIngestion, value.UnresolvedGapCount,
            value.SuspectBarCount, value.InvalidBarCount, value.ContractCatalogLastUpdated));
    }

    [HttpPost("catalog/sync")]
    public async Task<ActionResult<MarketDataJobResponse>> SynchronizeCatalog(CancellationToken token)
    {
        var result = await jobs.QueueCatalogSyncAsync(token);
        return AcceptedAtAction(nameof(GetBackfill), new { id = result.Id }, Map(result));
    }

    [HttpPost("synthetic-fixture")]
    public async Task<ActionResult<MarketDataJobResponse>> LoadSyntheticFixture(CancellationToken token)
    {
        var result = await jobs.QueueSyntheticFixtureAsync(token);
        return AcceptedAtAction(nameof(GetBackfill), new { id = result.Id }, Map(result));
    }

    private static FuturesProductResponse Map(FuturesProductModel value) => new(value.Id, value.RootSymbol,
        value.Name, value.Exchange, value.Currency, value.TickSize, value.TickValue, value.PointValue, value.IsActive);
    private static FuturesContractResponse Map(FuturesContractModel value) => new(value.Id, value.RootSymbol,
        value.Symbol, value.ProviderSymbol, value.ExpirationAt, value.ProviderInstrumentId, value.IsActive);
    private static MarketBarResponse Map(MarketBarDto value) => new(value.Id, value.RootSymbol, value.ContractSymbol,
        (MarketTimeframe)value.Timeframe, value.OpenTimeUtc, value.CloseTimeUtc, value.Open, value.High,
        value.Low, value.Close, value.Volume, (MarketDataQualityStatus)value.QualityStatus,
        value.AlignmentProfile, value.IsFirstBarAfterRoll, value.PreviousContractSymbol);
    private static MarketDataJobResponse Map(MarketDataJobModel value) => new(value.Id,
        (MarketDataJobType)value.Type, (MarketDataJobStatus)value.Status, value.IngestionRunId,
        value.AttemptCount, value.ProcessedCount, value.TotalCount, value.ErrorCode,
        value.SafeFailureReason, value.CreatedAt, value.CompletedAt);
    private static MarketDataIngestionResponse Map(MarketDataIngestionModel value) => new(value.Id,
        value.Provider, (MarketDataIngestionType)value.Type, value.RootSymbol, (MarketTimeframe)value.Timeframe,
        (MarketDataIngestionStatus)value.Status, value.ProviderRecordCount, value.InsertedCount,
        value.UpdatedCount, value.DuplicateCount, value.RejectedCount, value.GapCount,
        value.ErrorCode, value.SafeFailureReason, value.StartedAt, value.CompletedAt);
    private static MarketDataGapResponse Map(MarketDataGapModel value) => new(value.Id, value.RootSymbol,
        value.ContractSymbol, (MarketTimeframe)value.Timeframe, value.FromUtc, value.ToUtc,
        value.ExpectedMissingBars, (MarketDataGapStatus)value.Status, value.DetectedAt, value.ResolvedAt);
}
