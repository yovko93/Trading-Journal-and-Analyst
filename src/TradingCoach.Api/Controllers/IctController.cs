using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Contracts.Ict;
using ContractMarketTimeframe = TradingCoach.Contracts.MarketData.MarketTimeframe;
using DomainDirection = TradingCoach.Domain.Enums.IctDirection;
using DomainFeatureState = TradingCoach.Domain.Enums.IctFeatureState;
using DomainFeatureType = TradingCoach.Domain.Enums.IctFeatureType;
using DomainMarketTimeframe = TradingCoach.Domain.Enums.MarketTimeframe;
using DomainScenarioState = TradingCoach.Domain.Enums.IctScenarioState;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ict")]
public sealed class IctController(IIctAnalysisService analyses, IIctModelMatcher models) : ControllerBase
{
    [HttpPost("analyses")]
    public async Task<ActionResult<IctAnalysisRunResponse>> Run(RequestIctAnalysis request,
        CancellationToken token)
    {
        var value = await analyses.QueueAsync(new(request.Symbol, request.From, request.To,
            (DomainMarketTimeframe)request.BaseTimeframe, request.ConfigurationVersion,
            request.ForceRecalculate), token);
        if (value.Status is TradingCoach.Domain.Enums.IctAnalysisRunStatus.Completed
            or TradingCoach.Domain.Enums.IctAnalysisRunStatus.CompletedWithWarnings)
            return Ok(Map(value));
        return AcceptedAtAction(nameof(GetAnalysis), new { analysisId = value.Id }, Map(value));
    }

    [HttpGet("analyses/{analysisId:guid}")]
    public async Task<ActionResult<IctAnalysisRunResponse>> GetAnalysis(Guid analysisId,
        CancellationToken token)
    {
        var value = await analyses.GetAsync(analysisId, token); return value is null ? NotFound() : Ok(Map(value));
    }

    [HttpGet("analyses/{analysisId:guid}/features")]
    public async Task<ActionResult<IctPagedResponse<IctFeatureResponse>>> GetFeatures(Guid analysisId,
        [FromQuery] IctFeatureType? featureType = null, [FromQuery] IctDirection? direction = null,
        [FromQuery] ContractMarketTimeframe? timeframe = null, [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null, [FromQuery] IctFeatureState? state = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 100, CancellationToken token = default)
    {
        var value = await analyses.GetFeaturesAsync(analysisId,
            featureType is null ? null : (DomainFeatureType)featureType,
            direction is null ? null : (DomainDirection)direction,
            timeframe is null ? null : (DomainMarketTimeframe)timeframe,
            from, to, state is null ? null : (DomainFeatureState)state, page, pageSize, token);
        return Ok(new IctPagedResponse<IctFeatureResponse>(value.Items.Select(Map).ToArray(),
            value.Page, value.PageSize, value.TotalCount));
    }

    [HttpGet("features/{featureId:guid}")]
    public async Task<ActionResult<IctFeatureResponse>> GetFeature(Guid featureId, CancellationToken token)
    {
        var value = await analyses.GetFeatureAsync(featureId, token); return value is null ? NotFound() : Ok(Map(value));
    }

    [HttpGet("analyses/{analysisId:guid}/scenarios")]
    public async Task<ActionResult<IctPagedResponse<IctScenarioResponse>>> GetScenarios(Guid analysisId,
        [FromQuery] DateTimeOffset? from = null, [FromQuery] DateTimeOffset? to = null,
        [FromQuery] IctDirection? direction = null, [FromQuery] IctScenarioState? state = null,
        [FromQuery] int? minimumScore = null, [FromQuery] string? modelCode = null,
        [FromQuery] string? session = null, [FromQuery] DayOfWeek? weekday = null,
        [FromQuery] bool? htfAligned = null, [FromQuery] bool? smtPresent = null,
        [FromQuery] bool? fvgPresent = null, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100, CancellationToken token = default)
    {
        var value = await analyses.GetScenariosAsync(analysisId, from, to,
            direction is null ? null : (DomainDirection)direction,
            state is null ? null : (DomainScenarioState)state, minimumScore, modelCode, session,
            weekday, htfAligned, smtPresent, fvgPresent, page, pageSize, token);
        return Ok(new IctPagedResponse<IctScenarioResponse>(value.Items.Select(Map).ToArray(),
            value.Page, value.PageSize, value.TotalCount));
    }

    [HttpGet("analyses/{analysisId:guid}/performance")]
    public async Task<ActionResult<IctScenarioPerformanceResponse>> GetPerformance(Guid analysisId,
        CancellationToken token)
    {
        var value = await analyses.GetPerformanceAsync(analysisId, token);
        return value is null ? NotFound() : Ok(new IctScenarioPerformanceResponse(value.ScenarioCount,
            value.TriggeredCount, value.TargetReachedCount, value.InvalidatedCount, value.AmbiguousCount,
            value.NotTriggeredCount, value.AverageMaximumFavorableExcursion,
            value.AverageMaximumAdverseExcursion));
    }

    [HttpGet("context")]
    public async Task<ActionResult<IctMarketContextResponse>> GetContext([FromQuery] string symbol,
        [FromQuery] DateTimeOffset timestamp, CancellationToken token)
    {
        var value = await analyses.GetContextAsync(symbol, timestamp, token);
        return value is null ? NotFound() : Ok(new IctMarketContextResponse(value.RootSymbol,
            value.TimestampUtc, value.SessionCode, value.Structures.Select(item =>
                new IctStructureContextResponse((ContractMarketTimeframe)item.Timeframe,
                    (IctStructureState)item.State, item.SourceFeatureId)).ToArray(),
            value.ActiveLiquidity.Select(Map).ToArray(), value.RecentSweeps.Select(Map).ToArray(),
            value.ActiveFairValueGaps.Select(Map).ToArray(), value.ActiveOrderBlocks.Select(Map).ToArray(),
            value.PriceLocation is null ? null : (IctPriceLocation)value.PriceLocation,
            value.RecentSmt.Select(Map).ToArray(), value.Scenarios.Select(Map).ToArray()));
    }

    [HttpGet("models")]
    public ActionResult<IReadOnlyList<IctModelDefinitionResponse>> GetModels() => Ok(models.GetDefinitions()
        .Select(value => new IctModelDefinitionResponse(value.Code, value.Name, value.Version,
            value.Description, value.RequiredRuleCodes, value.OptionalRuleCodes,
            value.InvalidationDescription, value.DiagramMetadata)).ToArray());

    private static IctAnalysisRunResponse Map(IctAnalysisRunModel value) => new(value.Id,
        value.RootSymbol, value.FuturesContractId, value.FromUtc, value.ToUtc,
        (ContractMarketTimeframe)value.BaseTimeframe, value.ConfigurationVersion,
        (IctAnalysisRunStatus)value.Status, value.MarketDataInputHash, value.AnalysisInputHash,
        value.FeatureCount, value.WarningCount, value.ProcessedBarCount, value.TotalBarCount,
        value.IsStale, value.StaleSince, value.StaleReason, value.ErrorCode,
        value.SafeFailureReason, value.StartedAt, value.CompletedAt, value.CreatedAt,
        value.Warnings.Select(item => new IctAnalysisWarningResponse((IctWarningCode)item.Code,
            item.Message, item.FromUtc, item.ToUtc)).ToArray());

    private static IctFeatureResponse Map(IctFeatureModel value) => new(value.Id, value.AnalysisRunId,
        value.RootSymbol, value.ContractSymbol, (IctFeatureType)value.FeatureType,
        (ContractMarketTimeframe)value.Timeframe, (IctDirection)value.Direction,
        value.DetectedAtUtc, value.ConfirmedAtUtc, value.InvalidatedAtUtc, value.Price,
        value.PriceLow, value.PriceHigh, (IctFeatureState)value.State, value.Strength,
        value.AlgorithmCode, value.AlgorithmVersion, value.EvidenceJson,
        value.EvidenceBars.Select(item => new IctEvidenceBarResponse(item.MarketBarId,
            (IctEvidenceRole)item.Role, item.ContractSymbol, item.OpenTimeUtc, item.Open,
            item.High, item.Low, item.Close)).ToArray(),
        value.SourceFeatures.Select(item => new IctSourceFeatureResponse(item.FeatureId,
            (IctFeatureType)item.FeatureType, item.Role)).ToArray(), value.ScenarioIds);

    private static IctScenarioResponse Map(IctScenarioModel value) => new(value.Id,
        value.AnalysisRunId, value.RootSymbol, value.EvaluatedAtUtc, (IctScenarioType)value.Type,
        (IctDirection)value.Direction, value.Score, value.EntryZoneLow, value.EntryZoneHigh,
        value.InvalidationPrice, (IctScenarioState)value.State, value.RuleSetVersion,
        value.ModelCode, value.InvalidationRuleCode, value.InvalidationFeatureId,
        value.SessionCode, value.HtfAligned, value.SmtPresent, value.FvgPresent,
        value.Factors.Select(item => new IctScenarioFactorResponse(item.RuleCode, item.Weight,
            item.Satisfied, item.EvidenceFeatureIds)).ToArray(),
        value.Objectives.Select(item => new IctScenarioObjectiveResponse(item.Sequence,
            item.Price, item.SourceFeatureId)).ToArray());
}
