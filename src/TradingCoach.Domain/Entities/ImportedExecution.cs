using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class ImportedExecution
{
    private readonly List<TradeExecution> _generatedExecutions = [];

    private ImportedExecution()
    {
    }

    public ImportedExecution(
        Guid importBatchId,
        Guid tradingAccountId,
        int sourceRowNumber,
        string instrument,
        string? contractSymbol,
        ExecutionSide side,
        decimal price,
        decimal quantity,
        DateTimeOffset executedAt,
        decimal commission,
        decimal fees,
        string? externalExecutionId,
        string? externalOrderId,
        string sourceExecutionKey,
        string sourceRowHash,
        string rawDataJson,
        DateTimeOffset createdAt)
    {
        if (sourceRowNumber < 1)
        {
            throw new DomainValidationException("SourceRowNumber must be greater than zero.");
        }

        Id = Guid.NewGuid();
        ImportBatchId = Guard.NotEmpty(importBatchId, nameof(importBatchId));
        TradingAccountId = Guard.NotEmpty(tradingAccountId, nameof(tradingAccountId));
        SourceRowNumber = sourceRowNumber;
        Instrument = Guard.Required(instrument, nameof(instrument)).ToUpperInvariant();
        ContractSymbol = Guard.Optional(contractSymbol)?.ToUpperInvariant();
        Side = Guard.Defined(side, nameof(side));
        Price = Guard.Positive(price, nameof(price));
        Quantity = Guard.Positive(quantity, nameof(quantity));
        ExecutedAt = Guard.Utc(executedAt);
        Commission = Guard.NonNegative(commission, nameof(commission));
        Fees = Guard.NonNegative(fees, nameof(fees));
        ExternalExecutionId = Guard.Optional(externalExecutionId);
        ExternalOrderId = Guard.Optional(externalOrderId);
        SourceExecutionKey = Guard.Required(sourceExecutionKey, nameof(sourceExecutionKey));
        SourceRowHash = Guard.Required(sourceRowHash, nameof(sourceRowHash));
        RawDataJson = Guard.Required(rawDataJson, nameof(rawDataJson));
        Status = ImportedExecutionStatus.Parsed;
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }
    public Guid ImportBatchId { get; private set; }
    public ImportBatch? ImportBatch { get; private set; }
    public Guid TradingAccountId { get; private set; }
    public TradingAccount? TradingAccount { get; private set; }
    public int SourceRowNumber { get; private set; }
    public string Instrument { get; private set; } = string.Empty;
    public string? ContractSymbol { get; private set; }
    public ExecutionSide Side { get; private set; }
    public decimal Price { get; private set; }
    public decimal Quantity { get; private set; }
    public DateTimeOffset ExecutedAt { get; private set; }
    public decimal Commission { get; private set; }
    public decimal Fees { get; private set; }
    public string? ExternalExecutionId { get; private set; }
    public string? ExternalOrderId { get; private set; }
    public string SourceExecutionKey { get; private set; } = string.Empty;
    public string SourceRowHash { get; private set; } = string.Empty;
    public ImportedExecutionStatus Status { get; private set; }
    public Guid? TradeId { get; private set; }
    public Trade? Trade { get; private set; }
    public Guid? TradeExecutionId { get; private set; }
    public TradeExecution? PrimaryTradeExecution { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorMessage { get; private set; }
    public string RawDataJson { get; private set; } = "{}";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public IReadOnlyCollection<TradeExecution> GeneratedExecutions => _generatedExecutions;

    public void MarkDuplicate(DateTimeOffset processedAt) =>
        SetOutcome(ImportedExecutionStatus.Duplicate, null, null, "DUPLICATE_EXECUTION",
            "This execution was already imported for this account and source.", processedAt);

    public void MarkGrouped(Guid tradeId, Guid primaryTradeExecutionId, DateTimeOffset processedAt) =>
        SetOutcome(ImportedExecutionStatus.Grouped, tradeId, primaryTradeExecutionId, null, null, processedAt);

    public void MarkSkipped(string errorCode, string errorMessage, DateTimeOffset processedAt) =>
        SetOutcome(ImportedExecutionStatus.Skipped, null, null, errorCode, errorMessage, processedAt);

    private void SetOutcome(
        ImportedExecutionStatus status,
        Guid? tradeId,
        Guid? tradeExecutionId,
        string? errorCode,
        string? errorMessage,
        DateTimeOffset processedAt)
    {
        if (Status != ImportedExecutionStatus.Parsed)
        {
            throw new DomainValidationException("An imported execution outcome cannot be changed once processed.");
        }

        Status = status;
        TradeId = tradeId;
        TradeExecutionId = tradeExecutionId;
        ErrorCode = Guard.Optional(errorCode);
        ErrorMessage = Guard.Optional(errorMessage);
        ProcessedAt = Guard.Utc(processedAt);
    }
}
