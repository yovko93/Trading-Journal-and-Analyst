using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class MarketDataIngestionRun
{
    private MarketDataIngestionRun() { }
    public MarketDataIngestionRun(string provider, MarketDataIngestionType type, string rootSymbol,
        Guid? futuresContractId, MarketTimeframe timeframe, DateTimeOffset requestedFrom,
        DateTimeOffset requestedTo, Guid? requestedByUserId, DateTimeOffset now)
    {
        if (requestedTo <= requestedFrom) throw new DomainValidationException("RequestedTo must be after RequestedFrom.");
        Id = Guid.NewGuid(); Provider = Guard.Required(provider, nameof(provider)); Type = Guard.Defined(type, nameof(type));
        RootSymbol = Guard.Required(rootSymbol, nameof(rootSymbol)).ToUpperInvariant(); FuturesContractId = futuresContractId;
        Timeframe = Guard.Defined(timeframe, nameof(timeframe)); RequestedFrom = Guard.Utc(requestedFrom);
        RequestedTo = Guard.Utc(requestedTo); RequestedByUserId = requestedByUserId;
        Status = MarketDataIngestionStatus.Pending; StartedAt = CreatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public MarketDataIngestionType Type { get; private set; }
    public string RootSymbol { get; private set; } = string.Empty;
    public Guid? FuturesContractId { get; private set; }
    public FuturesContract? FuturesContract { get; private set; }
    public MarketTimeframe Timeframe { get; private set; }
    public DateTimeOffset RequestedFrom { get; private set; }
    public DateTimeOffset RequestedTo { get; private set; }
    public DateTimeOffset? EffectiveFrom { get; private set; }
    public DateTimeOffset? EffectiveTo { get; private set; }
    public MarketDataIngestionStatus Status { get; private set; }
    public int ProviderRecordCount { get; private set; }
    public int InsertedCount { get; private set; }
    public int UpdatedCount { get; private set; }
    public int DuplicateCount { get; private set; }
    public int RejectedCount { get; private set; }
    public int GapCount { get; private set; }
    public string? ProviderRequestId { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? SafeFailureReason { get; private set; }
    public Guid? RequestedByUserId { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void Start(DateTimeOffset now) { Status = MarketDataIngestionStatus.Running; StartedAt = Guard.Utc(now); }
    public void Complete(int providerRecords, int inserted, int updated, int duplicates, int rejected,
        int gaps, DateTimeOffset? effectiveFrom, DateTimeOffset? effectiveTo, string? providerRequestId, DateTimeOffset now)
    {
        ProviderRecordCount = Guard.NonNegative(providerRecords, nameof(providerRecords));
        InsertedCount = Guard.NonNegative(inserted, nameof(inserted)); UpdatedCount = Guard.NonNegative(updated, nameof(updated));
        DuplicateCount = Guard.NonNegative(duplicates, nameof(duplicates)); RejectedCount = Guard.NonNegative(rejected, nameof(rejected));
        GapCount = Guard.NonNegative(gaps, nameof(gaps)); EffectiveFrom = effectiveFrom?.ToUniversalTime();
        EffectiveTo = effectiveTo?.ToUniversalTime(); ProviderRequestId = Guard.Optional(providerRequestId);
        Status = rejected > 0 || gaps > 0 ? MarketDataIngestionStatus.CompletedWithWarnings : MarketDataIngestionStatus.Completed;
        CompletedAt = Guard.Utc(now);
    }
    public void Fail(string code, string reason, DateTimeOffset now)
    {
        Status = MarketDataIngestionStatus.Failed; ErrorCode = Guard.Required(code, nameof(code));
        SafeFailureReason = Guard.Required(reason, nameof(reason)); CompletedAt = Guard.Utc(now);
    }
}

public sealed class MarketDataGap
{
    private MarketDataGap() { }
    public MarketDataGap(Guid futuresContractId, MarketTimeframe timeframe, DateTimeOffset fromUtc,
        DateTimeOffset toUtc, int expectedMissingBars, DateTimeOffset now)
    {
        if (toUtc <= fromUtc || expectedMissingBars < 1) throw new DomainValidationException("Market data gap is invalid.");
        Id = Guid.NewGuid(); FuturesContractId = Guard.NotEmpty(futuresContractId, nameof(futuresContractId));
        Timeframe = Guard.Defined(timeframe, nameof(timeframe)); FromUtc = Guard.Utc(fromUtc); ToUtc = Guard.Utc(toUtc);
        ExpectedMissingBars = expectedMissingBars; Status = MarketDataGapStatus.Open; DetectedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public Guid FuturesContractId { get; private set; }
    public FuturesContract? FuturesContract { get; private set; }
    public MarketTimeframe Timeframe { get; private set; }
    public DateTimeOffset FromUtc { get; private set; }
    public DateTimeOffset ToUtc { get; private set; }
    public int ExpectedMissingBars { get; private set; }
    public MarketDataGapStatus Status { get; private set; }
    public DateTimeOffset DetectedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public void BeginRepair() { if (Status != MarketDataGapStatus.Open) throw new DomainValidationException("Only open gaps may be repaired."); Status = MarketDataGapStatus.Repairing; }
    public void RepairIncomplete() => Status = MarketDataGapStatus.Open;
    public void Resolve(DateTimeOffset now) { Status = MarketDataGapStatus.Resolved; ResolvedAt = Guard.Utc(now); }
}

public sealed class MarketCalendarOverride
{
    private MarketCalendarOverride() { }
    public MarketCalendarOverride(string product, DateOnly date, MarketCalendarOverrideType type,
        TimeOnly? openLocal, TimeOnly? closeLocal, string timeZoneId, string source, DateTimeOffset now)
    {
        Id = Guid.NewGuid(); Product = Guard.Required(product, nameof(product)).ToUpperInvariant(); Date = date;
        Type = Guard.Defined(type, nameof(type)); OpenLocal = openLocal; CloseLocal = closeLocal;
        TimeZoneId = Guard.Required(timeZoneId, nameof(timeZoneId)); Source = Guard.Required(source, nameof(source));
        CreatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public string Product { get; private set; } = string.Empty;
    public DateOnly Date { get; private set; }
    public MarketCalendarOverrideType Type { get; private set; }
    public TimeOnly? OpenLocal { get; private set; }
    public TimeOnly? CloseLocal { get; private set; }
    public string TimeZoneId { get; private set; } = string.Empty;
    public string Source { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
}

public sealed class MarketDataJob
{
    private MarketDataJob() { }
    public MarketDataJob(MarketDataJobType jobType, string requestJson, Guid? requestedByUserId,
        DateTimeOffset scheduledFor, int maxAttempts, DateTimeOffset now)
    {
        if (maxAttempts is < 1 or > 20) throw new DomainValidationException("MaxAttempts must be between 1 and 20.");
        Id = Guid.NewGuid(); JobType = Guard.Defined(jobType, nameof(jobType)); RequestJson = Guard.Required(requestJson, nameof(requestJson));
        RequestedByUserId = requestedByUserId; Status = MarketDataJobStatus.Pending; ScheduledFor = Guard.Utc(scheduledFor);
        MaxAttempts = maxAttempts; CreatedAt = UpdatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public MarketDataJobType JobType { get; private set; }
    public MarketDataJobStatus Status { get; private set; }
    public string RequestJson { get; private set; } = string.Empty;
    public Guid? RequestedByUserId { get; private set; }
    public Guid? IngestionRunId { get; private set; }
    public DateTimeOffset ScheduledFor { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; }
    public int ProcessedCount { get; private set; }
    public int TotalCount { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }
    public string? LeaseOwner { get; private set; }
    public DateTimeOffset? LeaseExpiresAt { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? SafeFailureReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public bool TryClaim(string owner, DateTimeOffset now, TimeSpan leaseDuration)
    {
        var utc = Guard.Utc(now); var eligible = Status == MarketDataJobStatus.Pending && ScheduledFor <= utc
            && (NextAttemptAt is null || NextAttemptAt <= utc) || Status == MarketDataJobStatus.Running && LeaseExpiresAt <= utc;
        if (!eligible || AttemptCount >= MaxAttempts || leaseDuration <= TimeSpan.Zero) return false;
        Status = MarketDataJobStatus.Running; AttemptCount++; LeaseOwner = Guard.Required(owner, nameof(owner));
        LeaseExpiresAt = utc.Add(leaseDuration); StartedAt ??= utc; NextAttemptAt = null; UpdatedAt = utc; return true;
    }
    public void LinkIngestion(Guid ingestionRunId, int totalCount, DateTimeOffset now)
    { IngestionRunId = Guard.NotEmpty(ingestionRunId, nameof(ingestionRunId)); TotalCount = Guard.NonNegative(totalCount, nameof(totalCount)); UpdatedAt = Guard.Utc(now); }
    public void ReportProgress(int processed, int total, DateTimeOffset now)
    { ProcessedCount = Guard.NonNegative(processed, nameof(processed)); TotalCount = Guard.NonNegative(total, nameof(total)); UpdatedAt = Guard.Utc(now); }
    public void Complete(DateTimeOffset now) { RequireRunning(); Status = MarketDataJobStatus.Completed; CompletedAt = Guard.Utc(now); UpdatedAt = CompletedAt.Value; Release(); }
    public void ScheduleRetry(string code, string reason, DateTimeOffset next, DateTimeOffset now)
    { RequireRunning(); Status = MarketDataJobStatus.Pending; ErrorCode = Guard.Required(code, nameof(code)); SafeFailureReason = Guard.Required(reason, nameof(reason)); NextAttemptAt = Guard.Utc(next); UpdatedAt = Guard.Utc(now); Release(); }
    public void Fail(string code, string reason, DateTimeOffset now)
    { if (Status is not (MarketDataJobStatus.Pending or MarketDataJobStatus.Running)) throw new DomainValidationException("Job cannot fail from its current state."); Status = MarketDataJobStatus.Failed; ErrorCode = Guard.Required(code, nameof(code)); SafeFailureReason = Guard.Required(reason, nameof(reason)); CompletedAt = Guard.Utc(now); UpdatedAt = CompletedAt.Value; Release(); }
    public void Cancel(DateTimeOffset now) { if (Status != MarketDataJobStatus.Pending) throw new DomainValidationException("Only pending jobs may be cancelled."); Status = MarketDataJobStatus.Cancelled; CompletedAt = Guard.Utc(now); UpdatedAt = CompletedAt.Value; }
    private void RequireRunning() { if (Status != MarketDataJobStatus.Running) throw new DomainValidationException("Job must be running."); }
    private void Release() { LeaseOwner = null; LeaseExpiresAt = null; }
}
