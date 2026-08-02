using TradingCoach.Application.Models;
using TradingCoach.Contracts.Trades;
using TradingCoach.Contracts.TradingAccounts;
using TradingCoach.Contracts.Importing;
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
            trade.AverageEntryPrice,
            trade.AverageExitPrice,
            trade.EnteredQuantity,
            trade.ExitedQuantity,
            trade.OpenQuantity,
            trade.ExecutionCount,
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

    public static TradeImportResponse Map(TradeImportResult result) =>
        new(
            result.ImportBatchId,
            (ContractEnums.ImportStatus)result.Status,
            result.OriginalFileName,
            result.FileHash,
            result.TotalRows,
            result.ImportedRows,
            result.SkippedRows,
            result.FailedRows,
            result.CreatedTrades,
            result.CreatedExecutions,
            result.Warnings,
            result.Errors.Select(error => new ImportErrorResponse(
                error.SourceRowNumber,
                error.ErrorCode,
                error.ErrorMessage)).ToArray());

    public static ImportBatchResponse Map(ImportBatchModel batch) =>
        new(
            batch.Id,
            batch.TradingAccountId,
            (ContractEnums.ImportSource)batch.Source,
            batch.OriginalFileName,
            batch.FileHash,
            (ContractEnums.ImportStatus)batch.Status,
            batch.TotalRows,
            batch.ImportedRows,
            batch.SkippedRows,
            batch.FailedRows,
            batch.CreatedTrades,
            batch.CreatedExecutions,
            batch.ErrorSummary,
            batch.StartedAt,
            batch.CompletedAt,
            batch.CreatedAt);

    public static PagedResponse<ImportRowResponse> Map(PagedResult<ImportRowModel> rows) =>
        new(
            rows.Items.Select(row => new ImportRowResponse(
                row.Id,
                row.SourceRowNumber,
                row.Instrument,
                row.ContractSymbol,
                row.Side is null ? null : (ContractEnums.ExecutionSide)row.Side,
                row.Price,
                row.Quantity,
                row.ExecutedAt,
                (ContractEnums.ImportedExecutionStatus)row.Status,
                row.TradeId,
                row.ErrorCode,
                row.ErrorMessage)).ToArray(),
            rows.Page,
            rows.PageSize,
            rows.TotalCount);
}
