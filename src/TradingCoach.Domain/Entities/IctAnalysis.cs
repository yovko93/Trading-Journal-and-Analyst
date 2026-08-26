using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class IctAnalysisRun
{
    private IctAnalysisRun() { }

    public IctAnalysisRun(string rootSymbol, Guid? futuresContractId, DateTimeOffset fromUtc,
        DateTimeOffset toUtc, MarketTimeframe baseTimeframe, string configurationVersion,
        string marketDataInputHash, string analysisInputHash, Guid requestedByUserId,
        int maxAttempts, DateTimeOffset now)
    {
        if (toUtc <= fromUtc) throw new DomainValidationException("Analysis range is invalid.");
        if (maxAttempts is < 1 or > 20) throw new DomainValidationException("MaxAttempts must be between 1 and 20.");
        Id = Guid.NewGuid();
        RootSymbol = Guard.Required(rootSymbol, nameof(rootSymbol)).ToUpperInvariant();
        FuturesContractId = futuresContractId;
        FromUtc = Guard.Utc(fromUtc); ToUtc = Guard.Utc(toUtc);
        BaseTimeframe = Guard.Defined(baseTimeframe, nameof(baseTimeframe));
        ConfigurationVersion = Guard.Required(configurationVersion, nameof(configurationVersion));
        MarketDataInputHash = RequireHash(marketDataInputHash, nameof(marketDataInputHash));
        AnalysisInputHash = RequireHash(analysisInputHash, nameof(analysisInputHash));
        RequestedByUserId = Guard.NotEmpty(requestedByUserId, nameof(requestedByUserId));
        MaxAttempts = maxAttempts; Status = IctAnalysisRunStatus.Pending;
        CreatedAt = Guard.Utc(now);
    }

    public Guid Id { get; private set; }
    public string RootSymbol { get; private set; } = string.Empty;
    public Guid? FuturesContractId { get; private set; }
    public FuturesContract? FuturesContract { get; private set; }
    public DateTimeOffset FromUtc { get; private set; }
    public DateTimeOffset ToUtc { get; private set; }
    public MarketTimeframe BaseTimeframe { get; private set; }
    public string ConfigurationVersion { get; private set; } = string.Empty;
    public IctAnalysisRunStatus Status { get; private set; }
    public string MarketDataInputHash { get; private set; } = string.Empty;
    public string AnalysisInputHash { get; private set; } = string.Empty;
    public int FeatureCount { get; private set; }
    public int WarningCount { get; private set; }
    public int ProcessedBarCount { get; private set; }
    public int TotalBarCount { get; private set; }
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; }
    public string? LeaseOwner { get; private set; }
    public DateTimeOffset? LeaseExpiresAt { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset? FailedAt { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? SafeFailureReason { get; private set; }
    public bool IsStale { get; private set; }
    public DateTimeOffset? StaleSince { get; private set; }
    public string? StaleReason { get; private set; }
    public Guid RequestedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public ICollection<IctFeature> Features { get; private set; } = [];
    public ICollection<IctScenario> Scenarios { get; private set; } = [];
    public ICollection<IctAnalysisWarning> Warnings { get; private set; } = [];

    public bool TryClaim(string owner, DateTimeOffset now, TimeSpan leaseDuration)
    {
        var utc = Guard.Utc(now);
        var eligible = Status == IctAnalysisRunStatus.Pending
            && (NextAttemptAt is null || NextAttemptAt <= utc)
            || Status == IctAnalysisRunStatus.Running && LeaseExpiresAt <= utc;
        if (!eligible || AttemptCount >= MaxAttempts || leaseDuration <= TimeSpan.Zero) return false;
        Status = IctAnalysisRunStatus.Running; AttemptCount++;
        LeaseOwner = Guard.Required(owner, nameof(owner)); LeaseExpiresAt = utc.Add(leaseDuration);
        StartedAt ??= utc; NextAttemptAt = null; return true;
    }

    public void ReportProgress(int processedBars, int totalBars)
    {
        if (processedBars < 0 || totalBars < 0 || processedBars > totalBars)
            throw new DomainValidationException("Analysis progress is invalid.");
        ProcessedBarCount = processedBars; TotalBarCount = totalBars;
    }

    public void Complete(int featureCount, int warningCount, DateTimeOffset now)
    {
        RequireRunning();
        FeatureCount = Guard.NonNegative(featureCount, nameof(featureCount));
        WarningCount = Guard.NonNegative(warningCount, nameof(warningCount));
        Status = warningCount == 0 ? IctAnalysisRunStatus.Completed : IctAnalysisRunStatus.CompletedWithWarnings;
        CompletedAt = Guard.Utc(now); ReleaseLease();
    }

    public void ScheduleRetry(string code, string reason, DateTimeOffset retryAt)
    {
        RequireRunning(); Status = IctAnalysisRunStatus.Pending;
        ErrorCode = Guard.Required(code, nameof(code)); SafeFailureReason = Guard.Required(reason, nameof(reason));
        NextAttemptAt = Guard.Utc(retryAt); ReleaseLease();
    }

    public void Fail(string code, string reason, DateTimeOffset now)
    {
        if (Status is not (IctAnalysisRunStatus.Pending or IctAnalysisRunStatus.Running))
            throw new DomainValidationException("Analysis cannot fail from its current state.");
        Status = IctAnalysisRunStatus.Failed; ErrorCode = Guard.Required(code, nameof(code));
        SafeFailureReason = Guard.Required(reason, nameof(reason)); FailedAt = Guard.Utc(now); ReleaseLease();
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status != IctAnalysisRunStatus.Pending) throw new DomainValidationException("Only pending analysis may be cancelled.");
        Status = IctAnalysisRunStatus.Cancelled; CompletedAt = Guard.Utc(now);
    }

    public void MarkStale(DateTimeOffset now, string reason)
    {
        if (IsStale) return;
        IsStale = true; StaleSince = Guard.Utc(now); StaleReason = Guard.Required(reason, nameof(reason));
    }

    private void RequireRunning()
    {
        if (Status != IctAnalysisRunStatus.Running) throw new DomainValidationException("Analysis must be running.");
    }
    private void ReleaseLease() { LeaseOwner = null; LeaseExpiresAt = null; }
    private static string RequireHash(string value, string name)
    {
        var hash = Guard.Required(value, name).ToUpperInvariant();
        if (hash.Length != 64 || hash.Any(character => !Uri.IsHexDigit(character)))
            throw new DomainValidationException($"{name} must be a SHA-256 hash.");
        return hash;
    }
}

public sealed class IctFeature
{
    private IctFeature() { }

    public IctFeature(Guid analysisRunId, string rootSymbol, string contractSymbol,
        IctFeatureType featureType, MarketTimeframe timeframe, IctDirection direction,
        DateTimeOffset detectedAtUtc, DateTimeOffset? confirmedAtUtc, decimal? price,
        decimal? priceLow, decimal? priceHigh, IctFeatureState state, decimal? strength,
        string algorithmCode, string algorithmVersion, string evidenceJson, DateTimeOffset now)
    {
        if (priceLow is not null && priceHigh is not null && priceLow > priceHigh)
            throw new DomainValidationException("Feature price bounds are invalid.");
        Id = Guid.NewGuid(); IctAnalysisRunId = Guard.NotEmpty(analysisRunId, nameof(analysisRunId));
        RootSymbol = Guard.Required(rootSymbol, nameof(rootSymbol)).ToUpperInvariant();
        ContractSymbol = Guard.Required(contractSymbol, nameof(contractSymbol)).ToUpperInvariant();
        FeatureType = Guard.Defined(featureType, nameof(featureType));
        Timeframe = Guard.Defined(timeframe, nameof(timeframe)); Direction = Guard.Defined(direction, nameof(direction));
        DetectedAtUtc = Guard.Utc(detectedAtUtc); ConfirmedAtUtc = confirmedAtUtc?.ToUniversalTime();
        Price = price; PriceLow = priceLow; PriceHigh = priceHigh; State = Guard.Defined(state, nameof(state));
        Strength = strength; AlgorithmCode = Guard.Required(algorithmCode, nameof(algorithmCode));
        AlgorithmVersion = Guard.Required(algorithmVersion, nameof(algorithmVersion));
        EvidenceJson = Guard.Required(evidenceJson, nameof(evidenceJson)); CreatedAt = Guard.Utc(now);
    }

    public Guid Id { get; private set; }
    public Guid IctAnalysisRunId { get; private set; }
    public IctAnalysisRun? IctAnalysisRun { get; private set; }
    public string RootSymbol { get; private set; } = string.Empty;
    public string ContractSymbol { get; private set; } = string.Empty;
    public IctFeatureType FeatureType { get; private set; }
    public MarketTimeframe Timeframe { get; private set; }
    public IctDirection Direction { get; private set; }
    public DateTimeOffset DetectedAtUtc { get; private set; }
    public DateTimeOffset? ConfirmedAtUtc { get; private set; }
    public DateTimeOffset? InvalidatedAtUtc { get; private set; }
    public decimal? Price { get; private set; }
    public decimal? PriceLow { get; private set; }
    public decimal? PriceHigh { get; private set; }
    public IctFeatureState State { get; private set; }
    public decimal? Strength { get; private set; }
    public string AlgorithmCode { get; private set; } = string.Empty;
    public string AlgorithmVersion { get; private set; } = string.Empty;
    public string EvidenceJson { get; private set; } = "{}";
    public DateTimeOffset CreatedAt { get; private set; }
    public ICollection<IctFeatureBarReference> BarReferences { get; private set; } = [];
    public ICollection<IctFeatureSourceReference> SourceReferences { get; private set; } = [];
    public ICollection<IctScenarioFeatureReference> ScenarioReferences { get; private set; } = [];

    public void Transition(IctFeatureState state, DateTimeOffset at, string evidenceJson)
    {
        State = Guard.Defined(state, nameof(state)); EvidenceJson = Guard.Required(evidenceJson, nameof(evidenceJson));
        if (state == IctFeatureState.Invalidated) InvalidatedAtUtc = Guard.Utc(at);
    }
}

public sealed class IctFeatureBarReference
{
    private IctFeatureBarReference() { }
    public IctFeatureBarReference(Guid featureId, Guid marketBarId, IctEvidenceRole role)
    { IctFeatureId = Guard.NotEmpty(featureId, nameof(featureId)); MarketBarId = Guard.NotEmpty(marketBarId, nameof(marketBarId)); Role = Guard.Defined(role, nameof(role)); }
    public Guid IctFeatureId { get; private set; }
    public IctFeature? IctFeature { get; private set; }
    public Guid MarketBarId { get; private set; }
    public MarketBar? MarketBar { get; private set; }
    public IctEvidenceRole Role { get; private set; }
}

public sealed class IctFeatureSourceReference
{
    private IctFeatureSourceReference() { }
    public IctFeatureSourceReference(Guid featureId, Guid sourceFeatureId, string role)
    { IctFeatureId = Guard.NotEmpty(featureId, nameof(featureId)); SourceFeatureId = Guard.NotEmpty(sourceFeatureId, nameof(sourceFeatureId)); Role = Guard.Required(role, nameof(role)); }
    public Guid IctFeatureId { get; private set; }
    public IctFeature? IctFeature { get; private set; }
    public Guid SourceFeatureId { get; private set; }
    public IctFeature? SourceFeature { get; private set; }
    public string Role { get; private set; } = string.Empty;
}

public sealed class LiquidityPool
{
    private LiquidityPool() { }
    public LiquidityPool(Guid analysisRunId, Guid sourceFeatureId, string rootSymbol, LiquidityType type,
        IctDirection expectedSweepDirection, decimal price, DateTimeOffset formedAtUtc,
        int touchCount, DateTimeOffset now)
    {
        if (touchCount < 1) throw new DomainValidationException("Liquidity touch count must be positive.");
        Id = Guid.NewGuid(); IctAnalysisRunId = Guard.NotEmpty(analysisRunId, nameof(analysisRunId));
        SourceFeatureId = Guard.NotEmpty(sourceFeatureId, nameof(sourceFeatureId));
        RootSymbol = Guard.Required(rootSymbol, nameof(rootSymbol)).ToUpperInvariant(); Type = Guard.Defined(type, nameof(type));
        ExpectedSweepDirection = Guard.Defined(expectedSweepDirection, nameof(expectedSweepDirection)); Price = price;
        FormedAtUtc = Guard.Utc(formedAtUtc); TouchCount = touchCount; IsActive = true; CreatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public Guid IctAnalysisRunId { get; private set; }
    public IctAnalysisRun? IctAnalysisRun { get; private set; }
    public Guid SourceFeatureId { get; private set; }
    public IctFeature? SourceFeature { get; private set; }
    public string RootSymbol { get; private set; } = string.Empty;
    public LiquidityType Type { get; private set; }
    public IctDirection ExpectedSweepDirection { get; private set; }
    public decimal Price { get; private set; }
    public DateTimeOffset FormedAtUtc { get; private set; }
    public DateTimeOffset? SweptAtUtc { get; private set; }
    public int TouchCount { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsSwept { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public void Sweep(DateTimeOffset at) { if (IsSwept) return; IsSwept = true; IsActive = false; SweptAtUtc = Guard.Utc(at); }
}

public sealed class IctSessionRange
{
    private IctSessionRange() { }
    public IctSessionRange(Guid analysisRunId, string rootSymbol, string sessionCode, DateOnly tradingDate,
        DateTimeOffset startUtc, DateTimeOffset endUtc, decimal open, decimal high, decimal low,
        decimal close, DateTimeOffset now)
    {
        if (endUtc <= startUtc || low > high) throw new DomainValidationException("Session range is invalid.");
        Id = Guid.NewGuid(); IctAnalysisRunId = Guard.NotEmpty(analysisRunId, nameof(analysisRunId));
        RootSymbol = Guard.Required(rootSymbol, nameof(rootSymbol)).ToUpperInvariant();
        SessionCode = Guard.Required(sessionCode, nameof(sessionCode)); TradingDate = tradingDate;
        StartUtc = Guard.Utc(startUtc); EndUtc = Guard.Utc(endUtc); Open = open; High = high; Low = low; Close = close;
        CreatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public Guid IctAnalysisRunId { get; private set; }
    public IctAnalysisRun? IctAnalysisRun { get; private set; }
    public string RootSymbol { get; private set; } = string.Empty;
    public string SessionCode { get; private set; } = string.Empty;
    public DateOnly TradingDate { get; private set; }
    public DateTimeOffset StartUtc { get; private set; }
    public DateTimeOffset EndUtc { get; private set; }
    public decimal Open { get; private set; }
    public decimal High { get; private set; }
    public decimal Low { get; private set; }
    public decimal Close { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}

public sealed class IctAnalysisWarning
{
    private IctAnalysisWarning() { }
    public IctAnalysisWarning(Guid analysisRunId, IctWarningCode code, string message,
        DateTimeOffset? fromUtc, DateTimeOffset? toUtc, DateTimeOffset now)
    {
        Id = Guid.NewGuid(); IctAnalysisRunId = Guard.NotEmpty(analysisRunId, nameof(analysisRunId));
        Code = Guard.Defined(code, nameof(code)); Message = Guard.Required(message, nameof(message));
        FromUtc = fromUtc?.ToUniversalTime(); ToUtc = toUtc?.ToUniversalTime(); CreatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public Guid IctAnalysisRunId { get; private set; }
    public IctAnalysisRun? IctAnalysisRun { get; private set; }
    public IctWarningCode Code { get; private set; }
    public string Message { get; private set; } = string.Empty;
    public DateTimeOffset? FromUtc { get; private set; }
    public DateTimeOffset? ToUtc { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
