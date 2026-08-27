using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.MarketAnalysis;
using TradingCoach.Contracts.Importing;
using ContractLanguage = TradingCoach.Contracts.Enums.WeeklyReviewAiOutputLanguage;
using ContractStatus = TradingCoach.Contracts.Enums.IctMarketAiAnalysisStatus;
using DomainLanguage = TradingCoach.Domain.Enums.WeeklyReviewAiOutputLanguage;
using DomainStatus = TradingCoach.Domain.Enums.IctMarketAiAnalysisStatus;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/market-analysis")]
public sealed class MarketAnalysisController(IIctMarketAiService service) : ControllerBase
{
    [HttpPost("ai-input-preview")]
    public async Task<ActionResult<IctMarketAiInputPreviewResponse>> Preview(IctMarketAiRequest request,
        CancellationToken cancellationToken) => Ok(Map(await service.PreviewAsync(request.AsOfUtc,
            (DomainLanguage)request.OutputLanguage, cancellationToken)));

    [HttpPost("ai-analyses")]
    public async Task<ActionResult<IctMarketAiQueueResponse>> Queue(IctMarketAiRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.QueueAsync(new(request.AsOfUtc,
            (DomainLanguage)request.OutputLanguage, request.ForceNewAnalysis), cancellationToken);
        var statusUrl = Url.ActionLink(nameof(Status), values: new { id = result.Analysis.Id })
            ?? $"/api/market-analysis/ai-analyses/{result.Analysis.Id:D}/status";
        var response = new IctMarketAiQueueResponse(Map(result.Analysis), result.CreatedNewRun, statusUrl);
        return result.IsCompletedEquivalent ? Ok(response) : Accepted(statusUrl, response);
    }

    [HttpGet("ai-analyses")]
    public async Task<ActionResult<PagedResponse<IctMarketAiAnalysisSummaryResponse>>> History(
        [FromQuery] DateTimeOffset? from = null, [FromQuery] DateTimeOffset? to = null,
        [FromQuery] ContractStatus? status = null, [FromQuery] ContractLanguage? language = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var result = await service.ListAsync(from, to, status is null ? null : (DomainStatus)status,
            language is null ? null : (DomainLanguage)language, page, pageSize, cancellationToken);
        return Ok(new PagedResponse<IctMarketAiAnalysisSummaryResponse>(result.Items.Select(Map).ToArray(),
            result.Page, result.PageSize, result.TotalCount));
    }

    [HttpGet("ai-analyses/{id:guid}")]
    public async Task<ActionResult<IctMarketAiAnalysisDetailsResponse>> Details(Guid id,
        CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(Map(result));
    }

    [HttpGet("ai-analyses/{id:guid}/status")]
    public async Task<ActionResult<IctMarketAiStatusResponse>> Status(Guid id,
        CancellationToken cancellationToken)
    {
        var result = await service.GetStatusAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(new IctMarketAiStatusResponse(result.AnalysisId,
            (ContractStatus)result.Status, result.AttemptCount, result.MaxAttempts, result.CreatedAt,
            result.StartedAt, result.NextAttemptAt, result.SafeProgressMessage, result.ErrorCode,
            result.SafeFailureReason, result.CanRetry, result.CanCancel, result.IsStale));
    }

    [HttpPost("ai-analyses/{id:guid}/retry")]
    public async Task<ActionResult<IctMarketAiAnalysisSummaryResponse>> Retry(Guid id,
        CancellationToken cancellationToken)
    {
        var result = await service.RetryAsync(id, cancellationToken);
        return result is null ? NotFound() : Accepted(Map(result));
    }

    [HttpPost("ai-analyses/{id:guid}/cancel")]
    public async Task<ActionResult<IctMarketAiAnalysisSummaryResponse>> Cancel(Guid id,
        CancellationToken cancellationToken)
    {
        var result = await service.CancelAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(Map(result));
    }

    [HttpGet("ai-analyses/{id:guid}/evidence")]
    public async Task<ActionResult<IctMarketAiEvidenceResponse>> Evidence(Guid id,
        CancellationToken cancellationToken)
    {
        var result = await service.GetEvidenceAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(new IctMarketAiEvidenceResponse(
            result.Features.Select(value => new IctMarketAiFeatureEvidenceResponse(value.FeatureId,
                value.FeatureType, value.Symbol, value.Timeframe, value.Direction, value.DetectedAtUtc,
                value.ConfirmedAtUtc, value.Price, value.PriceLow, value.PriceHigh, value.State,
                value.SourceFeatureIds)).ToArray(), result.Scenarios.Select(value =>
                new IctMarketAiScenarioEvidenceResponse(value.ScenarioId, value.Symbol,
                    value.EvaluatedAtUtc, value.Type, value.Direction, value.State,
                    value.ConfluenceScore, value.ModelCode, value.EntryZoneLow, value.EntryZoneHigh,
                    value.InvalidationPrice, value.Objectives.Select(item =>
                        new IctMarketAiObjectiveEvidenceResponse(item.Price, item.FeatureId)).ToArray(),
                    value.Factors.Select(item => new IctMarketAiFactorEvidenceResponse(item.RuleCode,
                        item.Weight, item.Satisfied, item.EvidenceFeatureIds)).ToArray(),
                    value.EvidenceFeatureIds, value.InvalidationRuleCode,
                    value.InvalidationFeatureId)).ToArray()));
    }

    private static IctMarketAiInputPreviewResponse Map(IctMarketAiInputPreview value) => new(
        value.AsOfUtc, value.Sources.Select(item => new IctMarketAiSourceResponse(item.IctAnalysisRunId,
            item.RootSymbol, item.MarketDataInputHash, item.IctAnalysisInputHash)).ToArray(),
        value.IctConfigurationVersion, value.FeatureCount, value.ScenarioCount,
        value.DataQualityWarnings, JsonSerializer.Deserialize<JsonElement>(value.StructuredInputJson),
        value.AiInputHash, value.AnalysisKey, value.PromptVersion, value.PromptHash,
        value.OutputSchemaVersion, value.OutputSchemaHash, value.Model,
        (ContractLanguage)value.OutputLanguage, value.ApproximateUtf8Bytes);

    private static IctMarketAiAnalysisSummaryResponse Map(IctMarketAiAnalysisSummaryModel value) => new(
        value.Id, value.AgentRunId, value.AsOfUtc, (ContractStatus)value.Status, value.Model,
        value.PromptVersion, value.OutputSchemaVersion, (ContractLanguage)value.OutputLanguage,
        value.Generation, value.IsCurrent, value.IsStale, value.StaleSince, value.StaleReason,
        value.NqDecision, value.EsDecision, value.YmDecision, value.CreatedAt, value.StartedAt,
        value.CompletedAt, value.AttemptCount, value.EstimatedCost, value.CostCurrency,
        value.AiInputHash, value.ErrorCode, value.SafeFailureReason);

    private static IctMarketAiAnalysisDetailsResponse Map(IctMarketAiAnalysisDetailsModel value) => new(
        Map(value.Summary), value.Output is null ? null : Map(value.Output),
        value.Sources.Select(item => new IctMarketAiSourceResponse(item.IctAnalysisRunId,
            item.RootSymbol, item.MarketDataInputHash, item.IctAnalysisInputHash)).ToArray(),
        value.IctConfigurationVersion, value.MarketDataInputHash, value.IctAnalysisInputHash,
        value.PromptHash, value.OutputSchemaHash, value.InputTokens, value.OutputTokens,
        value.CachedInputTokens, value.ReasoningTokens, value.WasSemanticRepairUsed,
        value.ProviderResponseId, value.ProviderRequestId, value.ClientRequestId,
        value.ValidationSummaryJson is null ? null
            : JsonSerializer.Deserialize<JsonElement>(value.ValidationSummaryJson));

    private static IctMarketAiOutputResponse Map(IctMarketAiOutput value) => new(value.SchemaVersion,
        value.AsOfUtc, value.MarketCondition, value.CrossMarketSummary,
        new(value.CrossMarket.OverallAlignment, value.CrossMarket.SmtPresent,
            value.CrossMarket.SmtDirection, value.CrossMarket.LeaderInstrument,
            value.CrossMarket.Summary, value.CrossMarket.SupportingFeatureIds,
            value.CrossMarket.Warnings), value.Instruments.Select(item =>
            new IctMarketAiInstrumentResponse(item.Symbol, item.Bias, item.Decision,
                item.MarketSummary, item.DrawOnLiquidity is null ? null : new(item.DrawOnLiquidity.FeatureId,
                    item.DrawOnLiquidity.Type, item.DrawOnLiquidity.Price, item.DrawOnLiquidity.Reason),
                item.PrimaryScenario is null ? null : Map(item.PrimaryScenario),
                item.AlternativeScenario is null ? null : Map(item.AlternativeScenario),
                item.SupportingFeatureIds, item.OpposingFeatureIds, item.MissingConfirmations,
                item.NoTradeConditions, item.RiskWarnings)).ToArray(), value.GlobalWarnings);

    private static IctMarketAiScenarioResponse Map(IctMarketAiScenarioOutput value) => new(
        value.ScenarioId, value.ModelCode, value.Direction, value.ScenarioState,
        value.ConfluenceScore, value.Thesis, value.EntryZoneLow, value.EntryZoneHigh,
        value.InvalidationPrice, value.Objectives.Select(item => new IctMarketAiObjectiveResponse(
            item.Price, item.FeatureId, item.Reason)).ToArray(),
        value.RequiredConditionsAlreadySatisfied, value.RequiredConditionsStillMissing,
        value.SupportingFeatureIds);
}
