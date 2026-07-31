using TradingCoach.Application.Models;
using TradingCoach.Contracts.Trades;
using TradingCoach.Contracts.TradingAccounts;
using ContractEnums = TradingCoach.Contracts.Enums;

namespace TradingCoach.Api.Mapping;

internal static class ApiContractMapper
{
    public static TradingAccountResponse Map(TradingAccountModel account) =>
        new(
            account.Id,
            account.UserId,
            account.Name,
            account.Broker,
            account.ExternalAccountId,
            (ContractEnums.AccountType)account.AccountType,
            account.StartingBalance,
            account.Currency,
            account.IsActive,
            account.CreatedAt,
            account.UpdatedAt);

    public static TradeResponse Map(TradeModel trade) =>
        new(
            trade.Id,
            trade.TradingAccountId,
            trade.Instrument,
            trade.ContractSymbol,
            (ContractEnums.TradeDirection)trade.Direction,
            (ContractEnums.TradeStatus)trade.Status,
            trade.OpenedAt,
            trade.ClosedAt,
            trade.InitialStopPrice,
            trade.PlannedTargetPrice,
            trade.PlannedRiskAmount,
            trade.GrossProfitLoss,
            trade.NetProfitLoss,
            trade.Commission,
            trade.Fees,
            trade.RMultiple,
            (ContractEnums.TradingSession)trade.Session,
            (ContractEnums.MarketBias)trade.HigherTimeframeBias,
            trade.FollowedTradingPlan,
            trade.SetupName,
            trade.Notes,
            trade.CreatedAt,
            trade.UpdatedAt,
            trade.Executions.Select(Map).ToArray(),
            trade.JournalEntries.Select(Map).ToArray());

    public static TradeExecutionResponse Map(TradeExecutionModel execution) =>
        new(
            execution.Id,
            execution.ExternalExecutionId,
            (ContractEnums.ExecutionSide)execution.Side,
            execution.Price,
            execution.Quantity,
            execution.ExecutedAt,
            execution.Commission,
            execution.Fees,
            (ContractEnums.ExecutionType)execution.ExecutionType,
            execution.CreatedAt);

    public static TradeJournalEntryResponse Map(TradeJournalEntryModel entry) =>
        new(
            entry.Id,
            (ContractEnums.JournalEntryType)entry.EntryType,
            (ContractEnums.TraderEmotion)entry.Emotion,
            entry.ConfidenceScore,
            entry.DisciplineScore,
            entry.Content,
            entry.CreatedAt,
            entry.UpdatedAt);
}
