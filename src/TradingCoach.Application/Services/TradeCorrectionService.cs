using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

internal sealed class TradeCorrectionService(ITradingCoachDbContext dbContext, ICurrentUser currentUser,
    IClock clock, IFuturesContractSpecificationProvider specifications,
    IWeeklyReviewStalenessService staleness) : ITradeCorrectionService
{
    private static readonly string[] CorrectedFields = ["instrument", "contractSymbol"];
    public async Task<TradeClassificationModel> CorrectAsync(CorrectTradeMetadataCommand command, CancellationToken token)
    {
        var userId = TradeMutationSupport.RequiredUser(currentUser);
        var trade = await dbContext.FindTradeAsync(command.TradeId, userId, true, token)
            ?? throw new EntityNotFoundException("Trade", command.TradeId);
        TradeMutationSupport.VerifyToken(trade, command.ExpectedConcurrencyToken);
        var reason = command.Reason?.Trim();
        if (reason is null || reason.Length is < 10 or > 1000)
            throw new DomainValidationException("Correction reason must be between 10 and 1000 characters.");
        var normalized = command.Instrument?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized)) throw new DomainValidationException("Instrument is required.");
        if (!string.Equals(normalized, trade.Instrument, StringComparison.Ordinal))
        {
            var oldSpec = specifications.GetSpecification(trade.Instrument);
            var newSpec = specifications.GetSpecification(normalized);
            if (oldSpec is null || newSpec is null || oldSpec.UsdPerPoint != newSpec.UsdPerPoint)
                throw new DomainValidationException("This instrument correction could change financial calculations. Projection reconciliation is required.");
        }

        await using var transaction = await dbContext.BeginTransactionAsync(token);
        var previous = new { instrument = trade.Instrument, contractSymbol = trade.ContractSymbol };
        if (!trade.CorrectLogicalMetadata(normalized, command.ContractSymbol, clock.UtcNow))
        {
            await transaction.CommitAsync(token);
            return TradeMutationSupport.Map(trade);
        }
        var current = new { instrument = trade.Instrument, contractSymbol = trade.ContractSymbol };
        dbContext.AddTradeAudit(new TradeChangeAudit(trade.Id, trade.TradingAccountId, userId,
            TradeChangeType.LogicalMetadataCorrected,
            TradeMutationSupport.Json(CorrectedFields),
            TradeMutationSupport.Json(previous), TradeMutationSupport.Json(current), reason, clock.UtcNow));
        await staleness.MarkAffectedReviewsStaleAsync(trade.Id, trade.TradingAccountId, trade.ClosedAt,
            "Logical trade display metadata changed.", token);
        await dbContext.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return TradeMutationSupport.Map(trade);
    }
}
