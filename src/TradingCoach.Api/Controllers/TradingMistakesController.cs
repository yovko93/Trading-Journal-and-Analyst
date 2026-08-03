using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.Trades;
using DomainEnums = TradingCoach.Domain.Enums;
using Contract = TradingCoach.Contracts.Enums;

namespace TradingCoach.Api.Controllers;

[ApiController, Authorize, Route("api/trading-mistakes")]
public sealed class TradingMistakesController(ITradeTaxonomyService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TradingMistakeResponse>>> List(
        [FromQuery] bool includeArchived = false, CancellationToken token = default) =>
        Ok((await service.ListMistakesAsync(includeArchived, token)).Select(Map).ToArray());

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TradingMistakeResponse>> Get(Guid id, CancellationToken token)
    { var value = await service.GetMistakeAsync(id, token); return value is null ? NotFound() : Ok(Map(value)); }

    [HttpPost]
    public async Task<ActionResult<TradingMistakeResponse>> Create(SaveTradingMistakeRequest request, CancellationToken token)
    { var value = await service.SaveMistakeAsync(Command(null, request), token); return CreatedAtAction(nameof(Get), new { id = value.Id }, Map(value)); }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TradingMistakeResponse>> Update(Guid id, SaveTradingMistakeRequest request, CancellationToken token) =>
        Ok(Map(await service.SaveMistakeAsync(Command(id, request), token)));
    [HttpPost("{id:guid}/archive")]
    public async Task<ActionResult<TradingMistakeResponse>> Archive(Guid id, CancellationToken token) => Ok(Map(await service.SetMistakeArchivedAsync(id, true, token)));
    [HttpPost("{id:guid}/reactivate")]
    public async Task<ActionResult<TradingMistakeResponse>> Reactivate(Guid id, CancellationToken token) => Ok(Map(await service.SetMistakeArchivedAsync(id, false, token)));

    private static SaveTradingMistakeCommand Command(Guid? id, SaveTradingMistakeRequest value) =>
        new(id, value.Name, value.Description, (DomainEnums.MistakeCategory)value.Category, (DomainEnums.MistakeSeverity)value.DefaultSeverity);
    private static TradingMistakeResponse Map(TradeMistakeDefinitionModel value) => new(value.Id, value.Name,
        value.Description, (Contract.MistakeCategory)value.Category, (Contract.MistakeSeverity)value.DefaultSeverity,
        value.IsActive, value.IsArchived, value.UsageCount, value.CreatedAt, value.UpdatedAt);
}
