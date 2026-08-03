using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Api.Mapping;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.Importing;
using TradingCoach.Contracts.WeeklyReviews;
using ContractDimension = TradingCoach.Contracts.Enums.WeeklyBreakdownDimension;
using ContractStatus = TradingCoach.Contracts.Enums.WeeklyReviewStatus;
using DomainDimension = TradingCoach.Domain.Enums.WeeklyBreakdownDimension;
using DomainStatus = TradingCoach.Domain.Enums.WeeklyReviewStatus;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/trading-accounts/{accountId:guid}/weekly-reviews")]
public sealed class WeeklyReviewsController(IWeeklyReviewService service) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<WeeklyReviewGenerationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<WeeklyReviewGenerationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WeeklyReviewGenerationResponse>> Generate(
        Guid accountId,
        GenerateWeeklyReviewRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.GenerateAsync(
            new(accountId, request.WeekStartDate, request.TimeZoneId, request.ForceRecalculate),
            cancellationToken);
        var response = new WeeklyReviewGenerationResponse(
            ApiContractMapper.Map(result.Review),
            result.Recalculated);
        return result.Created
            ? CreatedAtAction(
                nameof(Get),
                new { accountId, reviewId = result.Review.Summary.Id },
                response)
            : Ok(response);
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<WeeklyReviewSummaryResponse>>> List(
        Guid accountId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] DateOnly? fromWeek = null,
        [FromQuery] DateOnly? toWeek = null,
        [FromQuery] ContractStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var reviews = await service.GetForAccountAsync(
            new WeeklyReviewQuery(
                accountId,
                fromWeek,
                toWeek,
                status is null ? null : (DomainStatus)status,
                page,
                pageSize),
            cancellationToken);
        return Ok(new PagedResponse<WeeklyReviewSummaryResponse>(
            reviews.Items.Select(ApiContractMapper.Map).ToArray(),
            reviews.Page,
            reviews.PageSize,
            reviews.TotalCount));
    }

    [HttpGet("{reviewId:guid}")]
    public async Task<ActionResult<WeeklyReviewDetailsResponse>> Get(
        Guid accountId,
        Guid reviewId,
        CancellationToken cancellationToken)
    {
        var review = await service.GetAsync(accountId, reviewId, cancellationToken);
        return review is null
            ? NotFound(new ProblemDetails { Status = 404, Title = "Weekly review not found" })
            : Ok(ApiContractMapper.Map(review));
    }

    [HttpGet("{reviewId:guid}/trades")]
    public async Task<ActionResult<PagedResponse<WeeklyReviewTradeResponse>>> Trades(
        Guid accountId,
        Guid reviewId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var trades = await service.GetTradesAsync(accountId, reviewId, page, pageSize, cancellationToken);
        return trades is null
            ? NotFound(new ProblemDetails { Status = 404, Title = "Weekly review not found" })
            : Ok(new PagedResponse<WeeklyReviewTradeResponse>(
                trades.Items.Select(ApiContractMapper.Map).ToArray(),
                trades.Page,
                trades.PageSize,
                trades.TotalCount));
    }

    [HttpGet("{reviewId:guid}/breakdowns")]
    public async Task<ActionResult<IReadOnlyList<WeeklyReviewBreakdownResponse>>> Breakdowns(
        Guid accountId,
        Guid reviewId,
        [FromQuery] ContractDimension? dimension = null,
        CancellationToken cancellationToken = default)
    {
        var items = await service.GetBreakdownsAsync(
            accountId,
            reviewId,
            dimension is null ? null : (DomainDimension)dimension,
            cancellationToken);
        return items is null
            ? NotFound(new ProblemDetails { Status = 404, Title = "Weekly review not found" })
            : Ok(items.Select(ApiContractMapper.Map).ToArray());
    }

    [HttpGet("{reviewId:guid}/equity-curve")]
    public async Task<ActionResult<IReadOnlyList<WeeklyReviewEquityPointResponse>>> EquityCurve(
        Guid accountId,
        Guid reviewId,
        CancellationToken cancellationToken)
    {
        var points = await service.GetEquityCurveAsync(accountId, reviewId, cancellationToken);
        return points is null
            ? NotFound(new ProblemDetails { Status = 404, Title = "Weekly review not found" })
            : Ok(points.Select(ApiContractMapper.Map).ToArray());
    }

    [HttpGet("{reviewId:guid}/findings")]
    public async Task<ActionResult<IReadOnlyList<WeeklyReviewFindingResponse>>> Findings(
        Guid accountId,
        Guid reviewId,
        CancellationToken cancellationToken)
    {
        var findings = await service.GetFindingsAsync(accountId, reviewId, cancellationToken);
        return findings is null
            ? NotFound(new ProblemDetails { Status = 404, Title = "Weekly review not found" })
            : Ok(findings.Select(ApiContractMapper.Map).ToArray());
    }
}
