using Microsoft.AspNetCore.Mvc;
using TradingCoach.Api.Mapping;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Contracts.TradingAccounts;
using DomainEnums = TradingCoach.Domain.Enums;

namespace TradingCoach.Api.Controllers;

[ApiController]
[Route("api/trading-accounts")]
public sealed class TradingAccountsController(ITradingAccountService service) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<TradingAccountResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TradingAccountResponse>> Create(
        CreateTradingAccountRequest request,
        CancellationToken cancellationToken)
    {
        var account = await service.CreateAsync(
            new CreateTradingAccountCommand(
                request.UserId,
                request.Name,
                request.Broker,
                request.ExternalAccountId,
                (DomainEnums.AccountType)request.AccountType,
                request.StartingBalance,
                request.Currency,
                request.IsActive),
            cancellationToken);
        var response = ApiContractMapper.Map(account);

        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TradingAccountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TradingAccountResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var account = await service.GetAsync(id, cancellationToken);
        return account is null
            ? NotFound(new ProblemDetails { Title = "Trading account not found", Status = 404 })
            : Ok(ApiContractMapper.Map(account));
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TradingAccountResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TradingAccountResponse>>> List(
        [FromQuery] Guid? userId,
        CancellationToken cancellationToken)
    {
        var accounts = await service.ListAsync(userId, cancellationToken);
        return Ok(accounts.Select(ApiContractMapper.Map).ToArray());
    }
}
