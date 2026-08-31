using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Contracts.Ict;
using TradingCoach.Contracts.MarketData;
using DomainScenarioState = TradingCoach.Domain.Enums.IctScenarioState;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ict/live")]
public sealed class IctLiveController(ILiveMarketDataQueryService live) : ControllerBase
{
    [HttpGet("context")]
    public async Task<ActionResult<LiveIctContextResponse>> GetContext(CancellationToken token) =>
        Ok(Map(await live.GetIctContextAsync(token)));

    [HttpGet("scenarios")]
    public async Task<ActionResult<IReadOnlyList<LiveIctScenarioResponse>>> GetScenarios(
        [FromQuery] string? symbol = null, [FromQuery] IctScenarioState? state = null,
        [FromQuery] int? minimumScore = null, CancellationToken token = default) =>
        Ok((await live.GetIctScenariosAsync(new(symbol,
                state is null ? null : (DomainScenarioState)state, minimumScore), token))
            .Select(MapScenario).ToArray());

    private static LiveIctContextResponse Map(LiveIctContextModel value) => new(value.AsOfUtc,
        value.Instruments.Select(item => new LiveIctInstrumentContextResponse(item.RootSymbol,
            item.LatestFinalizedBarUtc, item.ContractSymbol, item.Features.Select(MapFeature).ToArray(),
            item.Scenarios.Select(MapScenario).ToArray(),
            MarketDataLiveController.MapFreshness(item.Freshness), item.Warnings)).ToArray(),
        value.IsSmtReady, value.CrossMarketSmt.Select(MapFeature).ToArray(), value.Warnings);

    private static LiveIctFeatureResponse MapFeature(IctDetectedFeature value) => new(value.Key,
        value.RootSymbol, value.ContractSymbol, (IctFeatureType)value.FeatureType,
        (MarketTimeframe)value.Timeframe, (IctDirection)value.Direction, value.DetectedAtUtc,
        value.ConfirmedAtUtc, value.InvalidatedAtUtc, value.Price, value.PriceLow,
        value.PriceHigh, (IctFeatureState)value.State, value.Strength,
        value.AlgorithmCode, value.AlgorithmVersion);

    private static LiveIctScenarioResponse MapScenario(IctDetectedScenario value) => new(value.Key,
        value.RootSymbol, value.EvaluatedAtUtc, (IctScenarioType)value.Type,
        (IctDirection)value.Direction, value.Score, value.EntryZoneLow, value.EntryZoneHigh,
        value.InvalidationPrice, (IctScenarioState)value.State, value.RuleSetVersion,
        value.ModelCode, value.InvalidationRuleCode, value.InvalidationFeatureKey,
        value.Factors.Select(item => new LiveIctScenarioFactorResponse(item.RuleCode,
            item.Weight, item.Satisfied, item.EvidenceFeatureKeys)).ToArray(),
        value.Objectives.Select(item => new LiveIctScenarioObjectiveResponse(item.Price,
            item.FeatureKey)).ToArray());
}
