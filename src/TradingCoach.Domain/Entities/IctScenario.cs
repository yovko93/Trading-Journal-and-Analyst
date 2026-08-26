using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class IctScenario
{
    private IctScenario() { }
    public IctScenario(Guid analysisRunId, string rootSymbol, DateTimeOffset evaluatedAtUtc,
        IctScenarioType type, IctDirection direction, int score, decimal? entryZoneLow,
        decimal? entryZoneHigh, decimal? invalidationPrice, IctScenarioState state,
        string ruleSetVersion, string modelCode, string invalidationRuleCode,
        Guid? invalidationFeatureId, DateTimeOffset now, string? sessionCode = null,
        bool htfAligned = false, bool smtPresent = false, bool fvgPresent = false)
    {
        if (entryZoneLow is not null && entryZoneHigh is not null && entryZoneLow > entryZoneHigh)
            throw new DomainValidationException("Scenario entry zone is invalid.");
        Id = Guid.NewGuid(); IctAnalysisRunId = Guard.NotEmpty(analysisRunId, nameof(analysisRunId));
        RootSymbol = Guard.Required(rootSymbol, nameof(rootSymbol)).ToUpperInvariant();
        EvaluatedAtUtc = Guard.Utc(evaluatedAtUtc); Type = Guard.Defined(type, nameof(type));
        Direction = Guard.Defined(direction, nameof(direction)); Score = score;
        EntryZoneLow = entryZoneLow; EntryZoneHigh = entryZoneHigh; InvalidationPrice = invalidationPrice;
        State = Guard.Defined(state, nameof(state)); RuleSetVersion = Guard.Required(ruleSetVersion, nameof(ruleSetVersion));
        ModelCode = Guard.Required(modelCode, nameof(modelCode));
        InvalidationRuleCode = Guard.Required(invalidationRuleCode, nameof(invalidationRuleCode));
        InvalidationFeatureId = invalidationFeatureId; SessionCode = sessionCode;
        HtfAligned = htfAligned; SmtPresent = smtPresent; FvgPresent = fvgPresent;
        CreatedAt = Guard.Utc(now);
    }
    public Guid Id { get; private set; }
    public Guid IctAnalysisRunId { get; private set; }
    public IctAnalysisRun? IctAnalysisRun { get; private set; }
    public string RootSymbol { get; private set; } = string.Empty;
    public DateTimeOffset EvaluatedAtUtc { get; private set; }
    public IctScenarioType Type { get; private set; }
    public IctDirection Direction { get; private set; }
    public int Score { get; private set; }
    public decimal? EntryZoneLow { get; private set; }
    public decimal? EntryZoneHigh { get; private set; }
    public decimal? InvalidationPrice { get; private set; }
    public IctScenarioState State { get; private set; }
    public string RuleSetVersion { get; private set; } = string.Empty;
    public string ModelCode { get; private set; } = string.Empty;
    public string InvalidationRuleCode { get; private set; } = string.Empty;
    public Guid? InvalidationFeatureId { get; private set; }
    public string? SessionCode { get; private set; }
    public bool HtfAligned { get; private set; }
    public bool SmtPresent { get; private set; }
    public bool FvgPresent { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public ICollection<IctScenarioFactor> Factors { get; private set; } = [];
    public ICollection<IctScenarioObjective> Objectives { get; private set; } = [];
    public ICollection<IctScenarioFeatureReference> FeatureReferences { get; private set; } = [];
    public IctScenarioOutcome? Outcome { get; private set; }
    public void Transition(IctScenarioState state) => State = Guard.Defined(state, nameof(state));
}

public sealed class IctScenarioFactor
{
    private IctScenarioFactor() { }
    public IctScenarioFactor(Guid scenarioId, string ruleCode, int weight, bool satisfied, string evidenceJson)
    { Id = Guid.NewGuid(); IctScenarioId = Guard.NotEmpty(scenarioId, nameof(scenarioId)); RuleCode = Guard.Required(ruleCode, nameof(ruleCode)); Weight = weight; Satisfied = satisfied; EvidenceJson = Guard.Required(evidenceJson, nameof(evidenceJson)); }
    public Guid Id { get; private set; }
    public Guid IctScenarioId { get; private set; }
    public IctScenario? IctScenario { get; private set; }
    public string RuleCode { get; private set; } = string.Empty;
    public int Weight { get; private set; }
    public bool Satisfied { get; private set; }
    public string EvidenceJson { get; private set; } = "[]";
}

public sealed class IctScenarioObjective
{
    private IctScenarioObjective() { }
    public IctScenarioObjective(Guid scenarioId, int sequence, decimal price, Guid sourceFeatureId)
    { IctScenarioId = Guard.NotEmpty(scenarioId, nameof(scenarioId)); Sequence = Guard.NonNegative(sequence, nameof(sequence)); Price = price; SourceFeatureId = Guard.NotEmpty(sourceFeatureId, nameof(sourceFeatureId)); }
    public Guid IctScenarioId { get; private set; }
    public IctScenario? IctScenario { get; private set; }
    public int Sequence { get; private set; }
    public decimal Price { get; private set; }
    public Guid SourceFeatureId { get; private set; }
    public IctFeature? SourceFeature { get; private set; }
}

public sealed class IctScenarioFeatureReference
{
    private IctScenarioFeatureReference() { }
    public IctScenarioFeatureReference(Guid scenarioId, Guid featureId, string role)
    { IctScenarioId = Guard.NotEmpty(scenarioId, nameof(scenarioId)); IctFeatureId = Guard.NotEmpty(featureId, nameof(featureId)); Role = Guard.Required(role, nameof(role)); }
    public Guid IctScenarioId { get; private set; }
    public IctScenario? IctScenario { get; private set; }
    public Guid IctFeatureId { get; private set; }
    public IctFeature? IctFeature { get; private set; }
    public string Role { get; private set; } = string.Empty;
}

public sealed class IctScenarioOutcome
{
    private IctScenarioOutcome() { }
    public IctScenarioOutcome(Guid scenarioId, DateTimeOffset? triggeredAtUtc,
        DateTimeOffset? firstTargetHitAtUtc, DateTimeOffset? invalidationHitAtUtc,
        decimal? maximumFavorableExcursion, decimal? maximumAdverseExcursion,
        IctScenarioOutcomeStatus status, DateTimeOffset now)
    {
        IctScenarioId = Guard.NotEmpty(scenarioId, nameof(scenarioId)); TriggeredAtUtc = triggeredAtUtc?.ToUniversalTime();
        FirstTargetHitAtUtc = firstTargetHitAtUtc?.ToUniversalTime(); InvalidationHitAtUtc = invalidationHitAtUtc?.ToUniversalTime();
        MaximumFavorableExcursion = maximumFavorableExcursion; MaximumAdverseExcursion = maximumAdverseExcursion;
        Status = Guard.Defined(status, nameof(status)); CreatedAt = Guard.Utc(now);
    }
    public Guid IctScenarioId { get; private set; }
    public IctScenario? IctScenario { get; private set; }
    public DateTimeOffset? TriggeredAtUtc { get; private set; }
    public DateTimeOffset? FirstTargetHitAtUtc { get; private set; }
    public DateTimeOffset? InvalidationHitAtUtc { get; private set; }
    public decimal? MaximumFavorableExcursion { get; private set; }
    public decimal? MaximumAdverseExcursion { get; private set; }
    public IctScenarioOutcomeStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
