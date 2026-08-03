using System.ComponentModel.DataAnnotations;
using TradingCoach.Contracts.Enums;

namespace TradingCoach.Contracts.Trades;

public sealed record TradeMistakeAssignmentRequest
{
    public Guid TradingMistakeId { get; init; }
    public MistakeSeverity Severity { get; init; }
    [StringLength(1000)] public string? Notes { get; init; }
}

public sealed record UpdateTradeClassificationRequest
{
    public Guid? TradingSetupId { get; init; }
    public TradingSession Session { get; init; }
    public MarketBias HigherTimeframeBias { get; init; }
    public bool FollowedTradingPlan { get; init; }
    [Range(0, double.MaxValue)] public decimal? PlannedRiskAmount { get; init; }
    [Range(typeof(decimal), "0.000001", "79228162514264337593543950335")] public decimal? InitialStopPrice { get; init; }
    [Range(typeof(decimal), "0.000001", "79228162514264337593543950335")] public decimal? PlannedTargetPrice { get; init; }
    [StringLength(8000)] public string? Notes { get; init; }
    [StringLength(4000)] public string? ClassificationNotes { get; init; }
    public TradeReviewStatus ReviewStatus { get; init; }
    public IReadOnlyCollection<Guid> TagIds { get; init; } = [];
    public IReadOnlyCollection<TradeMistakeAssignmentRequest> Mistakes { get; init; } = [];
    [Required] public required string ExpectedConcurrencyToken { get; init; }
}

public sealed record FreezeTradeRequest
{
    [Required] public required string ExpectedConcurrencyToken { get; init; }
}

public sealed record UnfreezeTradeRequest
{
    [Required, StringLength(500, MinimumLength = 10)] public required string Reason { get; init; }
    [Required] public required string ExpectedConcurrencyToken { get; init; }
}

public sealed record CorrectTradeMetadataRequest
{
    [Required, StringLength(32)] public required string Instrument { get; init; }
    [StringLength(48)] public string? ContractSymbol { get; init; }
    [Required, StringLength(1000, MinimumLength = 10)] public required string Reason { get; init; }
    [Required] public required string ExpectedConcurrencyToken { get; init; }
}

public sealed record TradeTagResponse(Guid Id, string Name, string? Description,
    bool IsActive, bool IsArchived, int UsageCount);
public sealed record AssignedTradeMistakeResponse(Guid Id, string Name, MistakeCategory Category,
    MistakeSeverity Severity, string? Notes);
public sealed record TradeClassificationResponse(Guid TradeId, Guid TradingAccountId,
    TradeReviewStatus ReviewStatus, DateTimeOffset? ReviewedAt, DateTimeOffset? FrozenAt,
    DateTimeOffset? ClassificationUpdatedAt, string ConcurrencyToken, Guid? TradingSetupId,
    string? SetupName, TradingSession Session, MarketBias HigherTimeframeBias,
    bool FollowedTradingPlan, decimal? PlannedRiskAmount, decimal? InitialStopPrice,
    decimal? PlannedTargetPrice, string? Notes, string? ClassificationNotes,
    IReadOnlyList<TradeTagResponse> Tags, IReadOnlyList<AssignedTradeMistakeResponse> Mistakes,
    int AffectedReviewCount, int StaleReviewCount);

public sealed record TradeAuditEntryResponse(Guid Id, TradeChangeType ChangeType,
    string ChangedFieldsJson, string? PreviousValuesJson, string? NewValuesJson,
    string? Reason, DateTimeOffset CreatedAt);

public sealed record SaveTradingSetupRequest
{
    [Required, StringLength(120)] public required string Name { get; init; }
    [StringLength(1000)] public string? Description { get; init; }
    [StringLength(4000)] public string? EntryModel { get; init; }
    [StringLength(4000)] public string? ConfirmationRules { get; init; }
    [StringLength(4000)] public string? InvalidationRules { get; init; }
    [StringLength(4000)] public string? TargetingRules { get; init; }
}
public sealed record TradingSetupResponse(Guid Id, string Name, string? Description, string? EntryModel,
    string? ConfirmationRules, string? InvalidationRules, string? TargetingRules,
    bool IsActive, bool IsArchived, int UsageCount, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record SaveTradingMistakeRequest
{
    [Required, StringLength(120)] public required string Name { get; init; }
    [StringLength(1000)] public string? Description { get; init; }
    public MistakeCategory Category { get; init; }
    public MistakeSeverity DefaultSeverity { get; init; }
}
public sealed record TradingMistakeResponse(Guid Id, string Name, string? Description,
    MistakeCategory Category, MistakeSeverity DefaultSeverity, bool IsActive, bool IsArchived,
    int UsageCount, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record SaveTagRequest
{
    [Required, StringLength(80)] public required string Name { get; init; }
    [StringLength(500)] public string? Description { get; init; }
}

public sealed record BulkClassificationItemRequest
{
    public Guid TradeId { get; init; }
    [Required] public required string ExpectedConcurrencyToken { get; init; }
}
public sealed record BulkClassificationRequest
{
    public BulkClassificationOperation Operation { get; init; }
    public string? Value { get; init; }
    [MinLength(1), MaxLength(50)] public IReadOnlyCollection<BulkClassificationItemRequest> Items { get; init; } = [];
}
public sealed record BulkClassificationItemResponse(Guid TradeId, bool Succeeded, string? Code,
    string? Message, string? ConcurrencyToken);
public sealed record BulkClassificationResponse(IReadOnlyList<BulkClassificationItemResponse> Items);
