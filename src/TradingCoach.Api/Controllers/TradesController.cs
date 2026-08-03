using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Api.Mapping;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.Trades;
using TradingCoach.Contracts.Importing;
using ContractTradeStatus = TradingCoach.Contracts.Enums.TradeStatus;
using DomainEnums = TradingCoach.Domain.Enums;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/trades")]
public sealed class TradesController(ITradeService service) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<TradeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TradeResponse>> Create(
        CreateTradeRequest request,
        CancellationToken cancellationToken = default)
    {
        var trade = await service.CreateAsync(
            new CreateTradeCommand(
                request.TradingAccountId,
                request.Instrument,
                request.ContractSymbol,
                (DomainEnums.TradeDirection)request.Direction,
                request.OpenedAt,
                request.InitialStopPrice,
                request.PlannedTargetPrice,
                request.PlannedRiskAmount,
                (DomainEnums.TradingSession)request.Session,
                (DomainEnums.MarketBias)request.HigherTimeframeBias,
                request.FollowedTradingPlan,
                request.SetupName,
                request.Notes),
            cancellationToken);
        var response = ApiContractMapper.Map(trade);

        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TradeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TradeResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var trade = await service.GetAsync(id, cancellationToken);
        return trade is null
            ? NotFound(new ProblemDetails { Title = "Trade not found", Status = 404 })
            : Ok(ApiContractMapper.Map(trade));
    }

    [HttpGet]
    [ProducesResponseType<PagedResponse<TradeResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<TradeResponse>>> List(
        [FromQuery] Guid? tradingAccountId,
        [FromQuery] string? instrument,
        [FromQuery] ContractTradeStatus? status,
        [FromQuery] Guid? tradingSetupId,
        [FromQuery] TradingCoach.Contracts.Enums.TradingSession? session,
        [FromQuery] TradingCoach.Contracts.Enums.TradeReviewStatus? reviewStatus,
        [FromQuery] bool? followedTradingPlan,
        [FromQuery] Guid? tradingMistakeId,
        [FromQuery] Guid? tagId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var trades = await service.ListAsync(
            new TradeQuery(
                tradingAccountId,
                instrument,
                status is null ? null : (DomainEnums.TradeStatus)status,
                page,
                pageSize,
                tradingSetupId,
                session is null ? null : (DomainEnums.TradingSession)session,
                reviewStatus is null ? null : (DomainEnums.TradeReviewStatus)reviewStatus,
                followedTradingPlan,
                tradingMistakeId,
                tagId,
                from,
                to),
            cancellationToken);
        return Ok(new PagedResponse<TradeResponse>(
            trades.Items.Select(ApiContractMapper.Map).ToArray(),
            trades.Page,
            trades.PageSize,
            trades.TotalCount));
    }

    [HttpPost("{tradeId:guid}/executions")]
    [ProducesResponseType<TradeExecutionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TradeExecutionResponse>> AddExecution(
        Guid tradeId,
        AddTradeExecutionRequest request,
        CancellationToken cancellationToken)
    {
        var execution = await service.AddExecutionAsync(
            tradeId,
            new AddTradeExecutionCommand(
                request.ExternalExecutionId,
                (DomainEnums.ExecutionSide)request.Side,
                request.Price,
                request.Quantity,
                request.ExecutedAt,
                request.Commission,
                request.Fees,
                (DomainEnums.ExecutionType)request.ExecutionType),
            cancellationToken);
        var response = ApiContractMapper.Map(execution);

        return CreatedAtAction(nameof(GetById), new { id = tradeId }, response);
    }

    [HttpPost("{tradeId:guid}/journal-entries")]
    [ProducesResponseType<TradeJournalEntryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TradeJournalEntryResponse>> AddJournalEntry(
        Guid tradeId,
        AddTradeJournalEntryRequest request,
        CancellationToken cancellationToken)
    {
        var entry = await service.AddJournalEntryAsync(
            tradeId,
            new AddTradeJournalEntryCommand(
                (DomainEnums.JournalEntryType)request.EntryType,
                (DomainEnums.TraderEmotion)request.Emotion,
                request.ConfidenceScore,
                request.DisciplineScore,
                request.Content),
            cancellationToken);
        var response = ApiContractMapper.Map(entry);

        return CreatedAtAction(nameof(GetById), new { id = tradeId }, response);
    }

    [HttpPut("{tradeId:guid}/journal-entries/{journalEntryId:guid}")]
    public async Task<ActionResult<TradeJournalEntryResponse>> UpdateJournalEntry(Guid tradeId,
        Guid journalEntryId, UpdateTradeJournalEntryRequest request, CancellationToken cancellationToken)
    {
        var value = await service.UpdateJournalEntryAsync(tradeId, journalEntryId,
            new UpdateJournalEntryCommand((DomainEnums.JournalEntryType)request.EntryType,
                (DomainEnums.TraderEmotion)request.Emotion, request.ConfidenceScore,
                request.DisciplineScore, request.Content, request.ExpectedConcurrencyToken), cancellationToken);
        return Ok(ApiContractMapper.Map(value));
    }

    [HttpDelete("{tradeId:guid}/journal-entries/{journalEntryId:guid}")]
    public async Task<IActionResult> DeleteJournalEntry(Guid tradeId, Guid journalEntryId,
        DeleteTradeJournalEntryRequest request, CancellationToken cancellationToken)
    {
        await service.DeleteJournalEntryAsync(tradeId, journalEntryId,
            request.ExpectedConcurrencyToken, cancellationToken);
        return NoContent();
    }
}
