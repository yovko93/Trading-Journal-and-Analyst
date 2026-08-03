using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.Trades;

namespace TradingCoach.Api.Controllers;

[ApiController, Authorize, Route("api/trading-setups")]
public sealed class TradingSetupsController(ITradeTaxonomyService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TradingSetupResponse>>> List(
        [FromQuery] bool includeArchived = false, CancellationToken token = default) =>
        Ok((await service.ListSetupsAsync(includeArchived, token)).Select(Map).ToArray());

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TradingSetupResponse>> Get(Guid id, CancellationToken token)
    {
        var value = await service.GetSetupAsync(id, token);
        return value is null ? NotFound() : Ok(Map(value));
    }

    [HttpPost]
    public async Task<ActionResult<TradingSetupResponse>> Create(SaveTradingSetupRequest request, CancellationToken token)
    {
        var value = await service.SaveSetupAsync(Command(null, request), token);
        return CreatedAtAction(nameof(Get), new { id = value.Id }, Map(value));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TradingSetupResponse>> Update(Guid id, SaveTradingSetupRequest request,
        CancellationToken token) => Ok(Map(await service.SaveSetupAsync(Command(id, request), token)));

    [HttpPost("{id:guid}/archive")]
    public async Task<ActionResult<TradingSetupResponse>> Archive(Guid id, CancellationToken token) =>
        Ok(Map(await service.SetSetupArchivedAsync(id, true, token)));

    [HttpPost("{id:guid}/reactivate")]
    public async Task<ActionResult<TradingSetupResponse>> Reactivate(Guid id, CancellationToken token) =>
        Ok(Map(await service.SetSetupArchivedAsync(id, false, token)));

    private static SaveTradingSetupCommand Command(Guid? id, SaveTradingSetupRequest value) =>
        new(id, value.Name, value.Description, value.EntryModel, value.ConfirmationRules,
            value.InvalidationRules, value.TargetingRules);
    private static TradingSetupResponse Map(TradeSetupModel value) => new(value.Id, value.Name,
        value.Description, value.EntryModel, value.ConfirmationRules, value.InvalidationRules,
        value.TargetingRules, value.IsActive, value.IsArchived, value.UsageCount,
        value.CreatedAt, value.UpdatedAt);
}
