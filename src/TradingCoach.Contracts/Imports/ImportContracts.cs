using TradingCoach.Contracts.Enums;

namespace TradingCoach.Contracts.Importing;

public sealed record TradeImportResponse(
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
    IReadOnlyList<ImportErrorResponse> Errors);

public sealed record ImportErrorResponse(
    int SourceRowNumber,
    string ErrorCode,
    string ErrorMessage);

public sealed record ImportBatchResponse(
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

public sealed record ImportRowResponse(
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

public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);
