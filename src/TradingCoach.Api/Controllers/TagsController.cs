using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.Trades;

namespace TradingCoach.Api.Controllers;

[ApiController, Authorize, Route("api/tags")]
public sealed class TagsController(ITradeTaxonomyService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TradeTagResponse>>> List([FromQuery] bool includeArchived = false, CancellationToken token = default) =>
        Ok((await service.ListTagsAsync(includeArchived, token)).Select(Map).ToArray());
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TradeTagResponse>> Get(Guid id, CancellationToken token)
    { var value = await service.GetTagAsync(id, token); return value is null ? NotFound() : Ok(Map(value)); }
    [HttpPost]
    public async Task<ActionResult<TradeTagResponse>> Create(SaveTagRequest request, CancellationToken token)
    { var value = await service.SaveTagAsync(new SaveTagCommand(null, request.Name, request.Description), token); return CreatedAtAction(nameof(Get), new { id = value.Id }, Map(value)); }
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TradeTagResponse>> Update(Guid id, SaveTagRequest request, CancellationToken token) =>
        Ok(Map(await service.SaveTagAsync(new SaveTagCommand(id, request.Name, request.Description), token)));
    [HttpPost("{id:guid}/archive")]
    public async Task<ActionResult<TradeTagResponse>> Archive(Guid id, CancellationToken token) => Ok(Map(await service.SetTagArchivedAsync(id, true, token)));
    [HttpPost("{id:guid}/reactivate")]
    public async Task<ActionResult<TradeTagResponse>> Reactivate(Guid id, CancellationToken token) => Ok(Map(await service.SetTagArchivedAsync(id, false, token)));
    private static TradeTagResponse Map(TradeTagModel value) => new(value.Id, value.Name, value.Description, value.IsActive, value.IsArchived, value.UsageCount);
}
