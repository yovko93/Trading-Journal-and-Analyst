using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Models;

public sealed record BrokerFileParseOptions(string? SourceTimeZoneId);

public sealed record NormalizedBrokerExecutionRow(
    int SourceRowNumber,
    string Instrument,
    string? ContractSymbol,
    ExecutionSide Side,
    decimal Price,
    decimal Quantity,
    DateTimeOffset ExecutedAt,
    decimal Commission,
    decimal Fees,
    string? ExternalExecutionId,
    string? ExternalOrderId,
    string RawDataJson);

public sealed record BrokerFileRowError(
    int SourceRowNumber,
    string ErrorCode,
    string ErrorMessage,
    string RawDataJson);

public sealed record BrokerFileParseResult(
    IReadOnlyList<NormalizedBrokerExecutionRow> Rows,
    IReadOnlyList<BrokerFileRowError> Errors,
    IReadOnlyList<string> DetectedHeaders,
    int TotalRows,
    string? FatalError)
{
    public bool IsFatal => !string.IsNullOrWhiteSpace(FatalError);
}

public sealed record TradeImportCommand(
    Guid TradingAccountId,
    ImportSource Source,
    string OriginalFileName,
    Stream Content,
    string? SourceTimeZoneId);

public sealed record ImportErrorModel(
    int SourceRowNumber,
    string ErrorCode,
    string ErrorMessage);

public sealed record TradeImportResult(
    Guid ImportBatchId,
    ImportStatus Status,
    string OriginalFileName,
    string FileHash,
    int TotalRows,
    int ImportedRows,
    int SkippedRows,
    int FailedRows,
    int CreatedTrades,
    int CreatedExecutions,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<ImportErrorModel> Errors);

public sealed record ImportBatchModel(
    Guid Id,
    Guid TradingAccountId,
    ImportSource Source,
    string OriginalFileName,
    string? FileHash,
    ImportStatus Status,
    int TotalRows,
    int ImportedRows,
    int SkippedRows,
    int FailedRows,
    int CreatedTrades,
    int CreatedExecutions,
    string? ErrorSummary,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset CreatedAt);

public sealed record ImportRowModel(
    Guid Id,
    int SourceRowNumber,
    string? Instrument,
    string? ContractSymbol,
    ExecutionSide? Side,
    decimal? Price,
    decimal? Quantity,
    DateTimeOffset? ExecutedAt,
    ImportedExecutionStatus Status,
    Guid? TradeId,
    string? ErrorCode,
    string? ErrorMessage);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
