using System.ComponentModel.DataAnnotations;
using TradingCoach.Contracts.Enums;

namespace TradingCoach.Contracts.Trades;

public sealed record CreateTradeRequest
{
    public Guid TradingAccountId { get; init; }

    [Required]
    [StringLength(32)]
    public required string Instrument { get; init; }

    [StringLength(48)]
    public string? ContractSymbol { get; init; }

    public TradeDirection Direction { get; init; }

    public DateTimeOffset OpenedAt { get; init; }

    public decimal? InitialStopPrice { get; init; }

    public decimal? PlannedTargetPrice { get; init; }

    [Range(0, double.MaxValue)]
    public decimal? PlannedRiskAmount { get; init; }

    public TradingSession Session { get; init; }

    public MarketBias HigherTimeframeBias { get; init; }

    public bool FollowedTradingPlan { get; init; }

    [StringLength(120)]
    public string? SetupName { get; init; }

    [StringLength(8000)]
    public string? Notes { get; init; }
}

public sealed record AddTradeExecutionRequest
{
    [StringLength(160)]
    public string? ExternalExecutionId { get; init; }

    public ExecutionSide Side { get; init; }

    [Range(typeof(decimal), "0.000001", "79228162514264337593543950335")]
    public decimal Price { get; init; }

    [Range(typeof(decimal), "0.0001", "79228162514264337593543950335")]
    public decimal Quantity { get; init; }

    public DateTimeOffset ExecutedAt { get; init; }

    [Range(0, double.MaxValue)]
    public decimal Commission { get; init; }

    [Range(0, double.MaxValue)]
    public decimal Fees { get; init; }

    public ExecutionType ExecutionType { get; init; }
}

public sealed record AddTradeJournalEntryRequest
{
    public JournalEntryType EntryType { get; init; }

    public TraderEmotion Emotion { get; init; }

    [Range(1, 10)]
    public int? ConfidenceScore { get; init; }

    [Range(1, 10)]
    public int? DisciplineScore { get; init; }

    [Required]
    [StringLength(8000)]
    public required string Content { get; init; }
}

public sealed record UpdateTradeJournalEntryRequest
{
    public JournalEntryType EntryType { get; init; }
    public TraderEmotion Emotion { get; init; }
    [Range(1, 10)] public int? ConfidenceScore { get; init; }
    [Range(1, 10)] public int? DisciplineScore { get; init; }
    [Required, StringLength(8000)] public required string Content { get; init; }
    [Required]
    public required string ExpectedConcurrencyToken { get; init; }
}

public sealed record DeleteTradeJournalEntryRequest
{
    [Required]
    public required string ExpectedConcurrencyToken { get; init; }
}

public sealed record TradeExecutionResponse(
    Guid Id,
    string? ExternalExecutionId,
    ExecutionSide Side,
    decimal Price,
    decimal Quantity,
    DateTimeOffset ExecutedAt,
    decimal Commission,
    decimal Fees,
    ExecutionType ExecutionType,
    DateTimeOffset CreatedAt);

public sealed record TradeJournalEntryResponse(
    Guid Id,
    JournalEntryType EntryType,
    TraderEmotion Emotion,
    int? ConfidenceScore,
    int? DisciplineScore,
    string Content,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool IsDeleted = false,
    DateTimeOffset? DeletedAt = null);

public sealed record TradeResponse(
    Guid Id,
    Guid TradingAccountId,
    string Instrument,
    string? ContractSymbol,
    TradeDirection Direction,
    TradeStatus Status,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ClosedAt,
    decimal? InitialStopPrice,
    decimal? PlannedTargetPrice,
    decimal? PlannedRiskAmount,
    decimal? GrossProfitLoss,
    decimal? NetProfitLoss,
    decimal? Commission,
    decimal? Fees,
    decimal? AverageEntryPrice,
    decimal? AverageExitPrice,
    decimal EnteredQuantity,
    decimal ExitedQuantity,
    decimal OpenQuantity,
    int ExecutionCount,
    decimal? RMultiple,
    TradingSession Session,
    MarketBias HigherTimeframeBias,
    bool FollowedTradingPlan,
    string? SetupName,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<TradeExecutionResponse> Executions,
    IReadOnlyList<TradeJournalEntryResponse> JournalEntries,
    TradeReviewStatus ReviewStatus = TradeReviewStatus.Unreviewed,
    DateTimeOffset? ReviewedAt = null,
    DateTimeOffset? FrozenAt = null,
    DateTimeOffset? ClassificationUpdatedAt = null,
    string ConcurrencyToken = "",
    Guid? TradingSetupId = null,
    string? ClassificationNotes = null,
    IReadOnlyList<TradeTagResponse>? Tags = null,
    IReadOnlyList<AssignedTradeMistakeResponse>? Mistakes = null,
    int AffectedReviewCount = 0,
    int StaleReviewCount = 0);
