using TradingCoach.Application.Models;
using TradingCoach.Contracts.Trades;
using TradingCoach.Contracts.TradingAccounts;
using TradingCoach.Contracts.Importing;
using TradingCoach.Contracts.WeeklyReviews;
using TradingCoach.Contracts.Automation;
using TradingCoach.Contracts.Notifications;
using ContractEnums = TradingCoach.Contracts.Enums;

namespace TradingCoach.Api.Mapping;

internal static class ApiContractMapper
{
    public static WeeklyAutomationSettingsResponse Map(WeeklyAutomationSettingsModel value) => new(
        value.Id, value.IsEnabled, value.TimeZoneId, value.RunDay, value.RunTimeLocal,
        value.GenerateStatistics, value.GenerateAiAnalysis,
        (ContractEnums.WeeklyReviewAiOutputLanguage)value.AiOutputLanguage,
        value.IncludeTradeNotes, value.IncludeJournalExcerpts, value.IncludeSetupDescriptions,
        value.IncludeMistakeNotes, value.SendInAppNotification, value.SendEmailNotification,
        value.MonthlyAiBudgetEnabled, value.MonthlyAiBudgetUsd, value.MaxAutomaticAiAnalysesPerDay,
        value.TradingAccountIds, value.LastScheduledAt, value.LastSuccessfulRunAt,
        value.LastFailedRunAt, value.CreatedAt, value.UpdatedAt);

    public static WeeklyScheduleOccurrenceResponse Map(WeeklyScheduleOccurrence value) => new(
        value.LocalDateTime, value.ScheduledForUtc, value.WeekStartDate, value.WeekEndDate,
        value.WasInvalidLocalTimeAdjusted, value.WasAmbiguousLocalTime);

    public static WeeklyAutomationRunResponse Map(WeeklyAutomationRunModel value) => new(
        value.Id, value.TradingAccountId, value.AccountName, value.WeekStartDate, value.WeekEndDate,
        value.TimeZoneId, (ContractEnums.WeeklyAutomationRunStatus)value.Status, value.WeeklyReviewId,
        value.WeeklyReviewAiAnalysisId, value.StatisticsRequested, value.AiRequested,
        value.StatisticsCompleted, value.AiCompleted, value.ScheduledFor, value.StartedAt,
        value.CompletedAt, value.ErrorCode, value.SafeFailureReason);

    public static NotificationResponse Map(NotificationModel value) => new(value.Id,
        (ContractEnums.NotificationType)value.Type, (ContractEnums.NotificationSeverity)value.Severity,
        value.Title, value.Message, value.ActionUrl, value.IsRead, value.ReadAt,
        value.RelatedWeeklyReviewId, value.RelatedWeeklyAiAnalysisId,
        value.RelatedAutomationRunId, value.CreatedAt);

    public static AiUsageTelemetryResponse Map(AiUsageTelemetryModel value) => new(
        value.From, value.To, value.TotalAnalyses, value.CompletedAnalyses, value.FailedAnalyses,
        value.SuccessRate, value.RetryRate, value.SemanticRepairRate, value.TotalInputTokens,
        value.TotalOutputTokens, value.TotalCachedInputTokens, value.EstimatedTotalCost,
        value.AverageProcessingDurationSeconds,
        value.ByDay.Select(item => new AiUsageDayResponse(item.Date, item.Analyses,
            item.InputTokens, item.OutputTokens, item.EstimatedCost)).ToArray(),
        value.ByModel.Select(item => new AiUsageGroupResponse(item.Key, item.Analyses,
            item.Failed, item.InputTokens, item.OutputTokens, item.EstimatedCost)).ToArray(),
        value.ByFailureCategory.Select(item => new AiUsageGroupResponse(item.Key, item.Analyses,
            item.Failed, item.InputTokens, item.OutputTokens, item.EstimatedCost)).ToArray());

    public static WeeklyReviewAiInputPreviewResponse Map(WeeklyReviewAiInputPreview preview)
    {
        using var document = System.Text.Json.JsonDocument.Parse(preview.StructuredInputJson);
        return new(document.RootElement.Clone(), preview.IncludedTradeCount, preview.IncludedTextFieldCount,
            preview.ExcludedFields, preview.TruncatedFieldCount, preview.ApproximateUtf8Bytes,
            preview.AiInputHash, preview.WeeklyReviewInputHash, preview.PromptVersion, preview.PromptHash,
            preview.OutputSchemaVersion, preview.OutputSchemaHash, preview.Model,
            (ContractEnums.WeeklyReviewAiOutputLanguage)preview.PrivacyOptions.OutputLanguage);
    }

    public static WeeklyReviewAiAnalysisSummaryResponse Map(WeeklyReviewAiAnalysisSummaryModel value) => new(
        value.Id, value.WeeklyReviewId, value.AgentRunId,
        (ContractEnums.WeeklyReviewAiAnalysisStatus)value.Status, value.IsCurrent,
        value.OverallAssessment, value.ExecutiveSummary, value.Model, value.PromptVersion,
        value.OutputSchemaVersion, (ContractEnums.WeeklyReviewAiOutputLanguage)value.OutputLanguage,
        value.Generation, value.CreatedAt, value.StartedAt, value.CompletedAt, value.AttemptCount,
        value.EstimatedCost, value.CostCurrency, value.AiInputHash, value.SafeFailureReason, value.ErrorCode);

    public static WeeklyReviewAiAnalysisDetailsResponse Map(WeeklyReviewAiAnalysisDetailsModel value) => new(
        Map(value.Summary), value.MainTheme, value.Strengths.Select(Map).ToArray(),
        value.Weaknesses.Select(Map).ToArray(), value.BehavioralPatterns.Select(Map).ToArray(),
        value.RuleViolations.Select(Map).ToArray(), value.RiskObservations.Select(Map).ToArray(),
        value.NextWeekPriorities.Select(Map).ToArray(), value.DataLimitations, value.PromptHash,
        value.OutputSchemaHash, value.WeeklyReviewInputHash, value.InputTokens, value.OutputTokens,
        value.CachedInputTokens, value.ReasoningTokens, value.WasSemanticRepairUsed,
        value.ProviderResponseId, value.ProviderRequestId, value.ClientRequestId,
        value.IncludedTradeNotes, value.IncludedJournalExcerpts, value.IncludedSetupDescriptions,
        value.IncludedMistakeNotes, value.SupersededAt);

    public static WeeklyReviewAiStatusResponse Map(WeeklyReviewAiStatusModel value) => new(
        value.AnalysisId, (ContractEnums.WeeklyReviewAiAnalysisStatus)value.Status, value.AttemptCount,
        value.MaxAttempts, value.CreatedAt, value.StartedAt, value.NextAttemptAt,
        value.SafeProgressMessage, value.SafeFailureReason, value.ErrorCode, value.CanRetry, value.CanCancel);

    private static WeeklyReviewAiInsightResponse Map(WeeklyReviewAiInsight value) => new(
        value.Title, value.Observation, value.EvidenceSummary, value.Recommendation,
        value.Severity, value.Confidence, value.SupportingTradeIds);

    private static WeeklyReviewAiPriorityResponse Map(WeeklyReviewAiPriority value) => new(
        value.Priority, value.Title, value.Action, value.Rationale, value.SuccessMeasure,
        value.SupportingTradeIds);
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
