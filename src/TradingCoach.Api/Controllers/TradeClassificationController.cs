using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Api.Mapping;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.Trades;
using DomainEnums = TradingCoach.Domain.Enums;

namespace TradingCoach.Api.Controllers;

[ApiController, Authorize, Route("api/trades")]
public sealed class TradeClassificationController(
    ITradeClassificationService classification,
    ITradeCorrectionService correction,
    ITradeAuditService audit) : ControllerBase
{
    [HttpGet("{tradeId:guid}/classification")]
    public async Task<ActionResult<TradeClassificationResponse>> Get(Guid tradeId, CancellationToken token)
    {
        var value = await classification.GetAsync(tradeId, token);
        return value is null ? NotFound() : Ok(ApiContractMapper.Map(value));
    }

    [HttpPut("{tradeId:guid}/classification")]
    public async Task<ActionResult<TradeClassificationResponse>> Update(Guid tradeId,
        UpdateTradeClassificationRequest request, CancellationToken token)
    {
        var value = await classification.UpdateAsync(new UpdateTradeClassificationCommand(tradeId,
            request.TradingSetupId, (DomainEnums.TradingSession)request.Session,
            (DomainEnums.MarketBias)request.HigherTimeframeBias, request.FollowedTradingPlan,
            request.PlannedRiskAmount, request.InitialStopPrice, request.PlannedTargetPrice,
            request.Notes, request.ClassificationNotes, (DomainEnums.TradeReviewStatus)request.ReviewStatus,
            request.TagIds, request.Mistakes.Select(item => new TradeMistakeAssignmentCommand(
                item.TradingMistakeId, (DomainEnums.MistakeSeverity)item.Severity, item.Notes)).ToArray(),
            request.ExpectedConcurrencyToken), token);
        return Ok(ApiContractMapper.Map(value));
    }

    [HttpPost("{tradeId:guid}/freeze")]
    public async Task<ActionResult<TradeClassificationResponse>> Freeze(Guid tradeId,
        FreezeTradeRequest request, CancellationToken token) =>
        Ok(ApiContractMapper.Map(await classification.FreezeAsync(
            new FreezeTradeCommand(tradeId, request.ExpectedConcurrencyToken), token)));

    [HttpPost("{tradeId:guid}/unfreeze")]
    public async Task<ActionResult<TradeClassificationResponse>> Unfreeze(Guid tradeId,
        UnfreezeTradeRequest request, CancellationToken token) =>
        Ok(ApiContractMapper.Map(await classification.UnfreezeAsync(
            new UnfreezeTradeCommand(tradeId, request.Reason, request.ExpectedConcurrencyToken), token)));

    [HttpPost("{tradeId:guid}/corrections")]
    public async Task<ActionResult<TradeClassificationResponse>> Correct(Guid tradeId,
        CorrectTradeMetadataRequest request, CancellationToken token) =>
        Ok(ApiContractMapper.Map(await correction.CorrectAsync(new CorrectTradeMetadataCommand(tradeId,
            request.Instrument, request.ContractSymbol, request.Reason, request.ExpectedConcurrencyToken), token)));

    [HttpGet("{tradeId:guid}/audit")]
    public async Task<ActionResult<IReadOnlyList<TradeAuditEntryResponse>>> Audit(Guid tradeId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken token = default)
    {
        var values = await audit.GetHistoryAsync(tradeId, page, pageSize, token);
        return Ok(values.Select(value => new TradeAuditEntryResponse(value.Id,
            (TradingCoach.Contracts.Enums.TradeChangeType)value.ChangeType, value.ChangedFieldsJson,
            value.PreviousValuesJson, value.NewValuesJson, value.Reason, value.CreatedAt)).ToArray());
    }

    [HttpPost("bulk-classification")]
    public async Task<ActionResult<BulkClassificationResponse>> Bulk(BulkClassificationRequest request,
        CancellationToken token)
    {
        var result = await classification.BulkUpdateAsync(new BulkClassificationCommand(
            (BulkClassificationOperation)request.Operation, request.Value,
            request.Items.Select(value => new BulkClassificationItem(value.TradeId,
                value.ExpectedConcurrencyToken)).ToArray()), token);
        return Ok(new BulkClassificationResponse(result.Items.Select(value =>
            new BulkClassificationItemResponse(value.TradeId, value.Succeeded, value.Code,
                value.Message, value.ConcurrencyToken)).ToArray()));
    }
}
