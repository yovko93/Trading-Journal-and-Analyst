using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Domain.Entities;

public sealed class ImportBatch
{
    private ImportBatch()
    {
    }

    public ImportBatch(
        Guid tradingAccountId,
        ImportSource source,
        string originalFileName,
        string? fileHash,
        ImportStatus status,
        int totalRows,
        int importedRows,
        int skippedRows,
        int failedRows,
        string? errorSummary,
        DateTimeOffset startedAt,
        DateTimeOffset? completedAt,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        TradingAccountId = Guard.NotEmpty(tradingAccountId, nameof(tradingAccountId));
        Source = Guard.Defined(source, nameof(source));
        OriginalFileName = Guard.Required(originalFileName, nameof(originalFileName));
        FileHash = Guard.Optional(fileHash);
        Status = Guard.Defined(status, nameof(status));
        TotalRows = Guard.NonNegative(totalRows, nameof(totalRows));
        ImportedRows = Guard.NonNegative(importedRows, nameof(importedRows));
        SkippedRows = Guard.NonNegative(skippedRows, nameof(skippedRows));
        FailedRows = Guard.NonNegative(failedRows, nameof(failedRows));
        ErrorSummary = Guard.Optional(errorSummary);
        StartedAt = Guard.Utc(startedAt);
        CompletedAt = completedAt is null ? null : Guard.Utc(completedAt.Value);
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }

    public Guid TradingAccountId { get; private set; }

    public TradingAccount? TradingAccount { get; private set; }

    public ImportSource Source { get; private set; }

    public string OriginalFileName { get; private set; } = string.Empty;

    public string? FileHash { get; private set; }

    public ImportStatus Status { get; private set; }

    public int TotalRows { get; private set; }

    public int ImportedRows { get; private set; }

    public int SkippedRows { get; private set; }

    public int FailedRows { get; private set; }

    public string? ErrorSummary { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
