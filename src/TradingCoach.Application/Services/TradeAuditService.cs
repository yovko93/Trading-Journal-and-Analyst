using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;

namespace TradingCoach.Application.Services;

internal sealed class TradeAuditService(ITradingCoachDbContext dbContext, ICurrentUser currentUser)
    : ITradeAuditService
{
    public async Task<IReadOnlyList<TradeAuditEntryModel>> GetHistoryAsync(Guid tradeId, int page,
        int pageSize, CancellationToken cancellationToken)
    {
        var userId = TradeMutationSupport.RequiredUser(currentUser);
        var trade = await dbContext.FindTradeAsync(tradeId, userId, false, cancellationToken);
        if (trade is null) throw new EntityNotFoundException("Trade", tradeId);
        var take = Math.Clamp(pageSize, 1, 100);
        var skip = (Math.Max(page, 1) - 1) * take;
        var audits = await dbContext.ListTradeAuditsAsync(tradeId, userId, skip, take, cancellationToken);
        return audits.Select(value => new TradeAuditEntryModel(value.Id, value.ChangeType,
            value.ChangedFieldsJson, value.PreviousValuesJson, value.NewValuesJson,
            value.Reason, value.CreatedAt)).ToArray();
    }
}
