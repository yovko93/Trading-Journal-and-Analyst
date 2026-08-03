using TradingCoach.Application.Models;
using TradingCoach.Contracts.Trades;
using TradingCoach.Contracts.TradingAccounts;
using TradingCoach.Contracts.Importing;
using TradingCoach.Contracts.WeeklyReviews;
using ContractEnums = TradingCoach.Contracts.Enums;

namespace TradingCoach.Api.Mapping;

internal static class ApiContractMapper
{
    public static WeeklyReviewSummaryResponse Map(WeeklyReviewSummaryModel review) =>
        new(
            review.Id,
            review.TradingAccountId,
            review.AccountName,
            review.Currency,
            review.WeekStartDate,
            review.WeekEndDate,
            review.TimeZoneId,
            (ContractEnums.WeeklyReviewStatus)review.Status,
            review.TradeCount,
            review.NetProfitLoss,
            review.WinRate,
            review.ProfitFactor,
            review.Expectancy,
            review.AverageRMultiple,
            review.MaximumDrawdown,
            review.PlanAdherenceRate,
            review.PerformanceScore,
            review.CalculationVersion,
            review.StatisticsCompletedAt,
            review.IsStale,
            review.StaleSince,
            review.StaleReason);

    public static WeeklyReviewDetailsResponse Map(WeeklyReviewDetailsModel review) =>
        new(
            Map(review.Summary),
            review.PeriodStartUtc,
            review.PeriodEndUtc,
            review.WinningTradeCount,
            review.LosingTradeCount,
            review.BreakevenTradeCount,
            review.GrossProfit,
            review.GrossLoss,
            review.LossRate,
            review.BreakevenRate,
            review.AverageWinner,
            review.AverageLoser,
            review.PayoffRatio,
            review.MedianRMultiple,
            review.BestRMultiple,
            review.WorstRMultiple,
            review.MaximumDrawdownPercent,
            review.AverageTradeDurationMinutes,
            review.MedianTradeDurationMinutes,
            review.MaximumWinningStreak,
            review.MaximumLosingStreak,
            review.LargestWinner,
            review.LargestLoser,
            review.InputHash,
            review.FailureReason,
            review.Warnings,
            review.Breakdowns.Select(Map).ToArray(),
            review.EquityCurve.Select(Map).ToArray(),
            review.Findings.Select(Map).ToArray(),
            review.Trades.Select(Map).ToArray());

    public static WeeklyReviewTradeResponse Map(WeeklyReviewTradeSnapshotModel trade) =>
        new(
            trade.Id,
            trade.TradeId,
            trade.ClosedAt,
            trade.Instrument,
            trade.ContractSymbol,
            (ContractEnums.TradeDirection)trade.Direction,
            trade.SetupName,
            (ContractEnums.TradingSession)trade.Session,
            trade.FollowedTradingPlan,
            trade.NetProfitLoss,
            trade.RMultiple,
            trade.PrimaryEmotion is null ? null : (ContractEnums.TraderEmotion)trade.PrimaryEmotion,
            trade.DurationMinutes,
            trade.Tags,
            trade.Mistakes,
            trade.Notes,
            trade.NotesTruncated,
            trade.JournalExcerpt,
            trade.JournalExcerptTruncated,
            trade.ClassificationNotes,
            trade.ClassificationNotesTruncated);

    public static WeeklyReviewBreakdownResponse Map(WeeklyReviewBreakdownModel item) =>
        new(
            item.Id,
            (ContractEnums.WeeklyBreakdownDimension)item.Dimension,
            item.Key,
            item.DisplayName,
            item.TradeCount,
            item.WinningTradeCount,
            item.LosingTradeCount,
            item.BreakevenTradeCount,
            item.NetProfitLoss,
            item.GrossProfit,
            item.GrossLoss,
            item.WinRate,
            item.ProfitFactor,
            item.Expectancy,
            item.AverageNetProfitLoss,
            item.AverageRMultiple,
            item.PlanAdherenceRate);

    public static WeeklyReviewEquityPointResponse Map(WeeklyReviewEquityPointModel point) =>
        new(
            point.Id,
            point.WeeklyReviewTradeSnapshotId,
            point.Sequence,
            point.Timestamp,
            point.TradeNetProfitLoss,
            point.CumulativeNetProfitLoss,
            point.RunningPeak,
            point.Drawdown,
            point.DrawdownPercent);

    public static WeeklyReviewFindingResponse Map(WeeklyReviewFindingModel finding) =>
        new(
            finding.Id,
            (ContractEnums.WeeklyFindingType)finding.FindingType,
            (ContractEnums.FindingSeverity)finding.Severity,
            (ContractEnums.FindingSource)finding.Source,
            finding.Title,
            finding.Description,
            finding.Recommendation,
            finding.SupportingTradeIds);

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
            trade.JournalEntries.Select(Map).ToArray(),
            (ContractEnums.TradeReviewStatus)trade.ReviewStatus,
            trade.ReviewedAt,
            trade.FrozenAt,
            trade.ClassificationUpdatedAt,
            trade.ConcurrencyToken,
            trade.TradingSetupId,
            trade.ClassificationNotes,
            trade.Tags?.Select(Map).ToArray(),
            trade.Mistakes?.Select(Map).ToArray(),
            trade.AffectedReviewCount,
            trade.StaleReviewCount);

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
            entry.UpdatedAt,
            entry.IsDeleted,
            entry.DeletedAt);

    public static TradeClassificationResponse Map(TradeClassificationModel trade) => new(
        trade.TradeId, trade.TradingAccountId, (ContractEnums.TradeReviewStatus)trade.ReviewStatus,
        trade.ReviewedAt, trade.FrozenAt, trade.ClassificationUpdatedAt, trade.ConcurrencyToken,
        trade.TradingSetupId, trade.SetupName, (ContractEnums.TradingSession)trade.Session,
        (ContractEnums.MarketBias)trade.HigherTimeframeBias, trade.FollowedTradingPlan,
        trade.PlannedRiskAmount, trade.InitialStopPrice, trade.PlannedTargetPrice, trade.Notes,
        trade.ClassificationNotes, trade.Tags.Select(Map).ToArray(), trade.Mistakes.Select(Map).ToArray(),
        trade.AffectedReviewCount, trade.StaleReviewCount);

    public static TradeTagResponse Map(TradeTagModel value) => new(value.Id, value.Name,
        value.Description, value.IsActive, value.IsArchived, value.UsageCount);

    public static AssignedTradeMistakeResponse Map(AssignedTradeMistakeModel value) => new(value.Id,
        value.Name, (ContractEnums.MistakeCategory)value.Category, (ContractEnums.MistakeSeverity)value.Severity, value.Notes);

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
