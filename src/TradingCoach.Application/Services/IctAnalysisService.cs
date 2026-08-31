using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class IctAnalysisService(
    ITradingCoachDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IMarketBarAggregator aggregator,
    ITradingDayResolver tradingDayResolver,
    IIctDetectionPipeline pipeline,
    IIctInputHasher inputHasher,
    IctEngineConfiguration configuration) : IIctAnalysisService, IIctAnalysisBarLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IctAnalysisRunModel> QueueAsync(IctAnalysisRequest request,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request); var root = MarketInstrumentCatalogService.NormalizeRoot(request.Symbol);
        var bars = await LoadBarsAsync(request with { Symbol = root }, cancellationToken);
        if (!bars.TryGetValue(root, out var rootBars) || rootBars.Count == 0)
            throw Validation("ICT_MARKET_DATA_NOT_AVAILABLE", "No usable persisted market bars exist for the requested analysis range.", MarketDataErrorKind.NotFound);
        var hashes = inputHasher.Hash(bars, request with { Symbol = root }, configuration);
        if (!request.ForceRecalculate)
        {
            var existing = await db.FindCompletedIctAnalysisRunByHashAsync(root, hashes.AnalysisHash,
                currentUser.UserId, cancellationToken);
            if (existing is not null) return Map(existing);
        }
        var run = new IctAnalysisRun(root, null, request.From, request.To, request.BaseTimeframe,
            configuration.Version, hashes.MarketDataHash, hashes.AnalysisHash, currentUser.UserId,
            configuration.MaxWorkerAttempts, clock.UtcNow);
        run.ReportProgress(0, rootBars.Count(value => value.Timeframe == request.BaseTimeframe));
        db.AddIctAnalysisRun(run); await db.SaveChangesAsync(cancellationToken); return Map(run);
    }

    public async Task<IctAnalysisRunModel?> GetAsync(Guid analysisId, CancellationToken cancellationToken)
    {
        var value = await db.FindIctAnalysisRunAsync(analysisId, false, cancellationToken);
        return value is null || value.RequestedByUserId != currentUser.UserId ? null : Map(value);
    }

    public async Task ExecuteAsync(Guid analysisId, CancellationToken cancellationToken)
    {
        var run = await db.FindIctAnalysisRunAsync(analysisId, true, cancellationToken)
            ?? throw Validation("ICT_ANALYSIS_NOT_FOUND", "The ICT analysis was not found.", MarketDataErrorKind.NotFound);
        if (run.Status != IctAnalysisRunStatus.Running)
            throw Validation("ICT_ANALYSIS_NOT_RUNNING", "The ICT analysis must be claimed before execution.", MarketDataErrorKind.Conflict);
        var request = new IctAnalysisRequest(run.RootSymbol, run.FromUtc, run.ToUtc, run.BaseTimeframe,
            run.ConfigurationVersion);
        var bars = await LoadBarsAsync(request, cancellationToken);
        var hashes = inputHasher.Hash(bars, request, configuration);
        if (!hashes.AnalysisHash.Equals(run.AnalysisInputHash, StringComparison.Ordinal))
            throw Validation("ICT_INPUT_CHANGED", "Market-data input changed after the analysis was queued. Queue a new analysis.", MarketDataErrorKind.Conflict);
        var tickSizes = CanonicalFuturesProductCatalog.Products.ToDictionary(value => value.RootSymbol,
            value => value.TickSize, StringComparer.OrdinalIgnoreCase);
        var result = pipeline.Analyze(bars, run.RootSymbol, tickSizes, configuration);
        var total = bars[run.RootSymbol].Count(value => value.Timeframe == run.BaseTimeframe);
        run.ReportProgress(total, total);
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var featureIds = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var detected in result.Features)
        {
            var entity = new IctFeature(run.Id, detected.RootSymbol, detected.ContractSymbol,
                detected.FeatureType, detected.Timeframe, detected.Direction, detected.DetectedAtUtc,
                detected.ConfirmedAtUtc, detected.Price, detected.PriceLow, detected.PriceHigh,
                detected.State, detected.Strength, detected.AlgorithmCode, detected.AlgorithmVersion,
                JsonSerializer.Serialize(detected.Evidence, JsonOptions), clock.UtcNow);
            if (detected.InvalidatedAtUtc is not null && detected.State == IctFeatureState.Invalidated)
                entity.Transition(IctFeatureState.Invalidated, detected.InvalidatedAtUtc.Value,
                    JsonSerializer.Serialize(detected.Evidence, JsonOptions));
            db.AddIctFeature(entity); featureIds[detected.Key] = entity.Id;
        }
        foreach (var detected in result.Features)
        {
            var featureId = featureIds[detected.Key];
            foreach (var evidence in detected.BarEvidence.Where(value => value.MarketBarId != Guid.Empty)
                         .DistinctBy(value => (value.MarketBarId, value.Role)))
                db.AddIctFeatureBarReference(new(featureId, evidence.MarketBarId, evidence.Role));
            foreach (var source in detected.SourceFeatures.Distinct())
                if (featureIds.TryGetValue(source.FeatureKey, out var sourceId) && sourceId != featureId)
                    db.AddIctFeatureSourceReference(new(featureId, sourceId, source.Role));
        }
        foreach (var detected in result.LiquidityPools)
        {
            if (!featureIds.TryGetValue(detected.SourceFeatureKey, out var sourceId)) continue;
            var pool = new LiquidityPool(run.Id, sourceId, detected.RootSymbol, detected.Type,
                detected.ExpectedSweepDirection, detected.Price, detected.FormedAtUtc,
                detected.TouchCount, clock.UtcNow);
            if (detected.SweptAtUtc is not null) pool.Sweep(detected.SweptAtUtc.Value);
            db.AddLiquidityPool(pool);
        }
        foreach (var detected in result.SessionRanges)
            db.AddIctSessionRange(new(run.Id, detected.RootSymbol, detected.SessionCode,
                detected.TradingDate, detected.StartUtc, detected.EndUtc, detected.Open,
                detected.High, detected.Low, detected.Close, clock.UtcNow));

        var scenarioIds = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var detected in result.Scenarios)
        {
            var entity = new IctScenario(run.Id, detected.RootSymbol, detected.EvaluatedAtUtc,
                detected.Type, detected.Direction, detected.Score, detected.EntryZoneLow,
                detected.EntryZoneHigh, detected.InvalidationPrice, detected.State,
                detected.RuleSetVersion, detected.ModelCode, detected.InvalidationRuleCode,
                detected.InvalidationFeatureKey is not null && featureIds.TryGetValue(detected.InvalidationFeatureKey, out var invalidationId)
                    ? invalidationId : null, clock.UtcNow, SessionAt(detected.EvaluatedAtUtc),
                detected.Factors.Any(value => value.RuleCode == "HTF_ALIGNMENT" && value.Satisfied),
                detected.Factors.Any(value => value.RuleCode.EndsWith("_SMT", StringComparison.Ordinal) && value.Satisfied),
                detected.Factors.Any(value => value.RuleCode.EndsWith("_FVG", StringComparison.Ordinal) && value.Satisfied));
            db.AddIctScenario(entity); scenarioIds[detected.Key] = entity.Id;
            foreach (var factor in detected.Factors)
            {
                var ids = factor.EvidenceFeatureKeys.Where(featureIds.ContainsKey).Select(key => featureIds[key]).Distinct().ToArray();
                db.AddIctScenarioFactor(new(entity.Id, factor.RuleCode, factor.Weight,
                    factor.Satisfied, JsonSerializer.Serialize(ids, JsonOptions)));
            }
            var sequence = 0;
            foreach (var objective in detected.Objectives)
                if (featureIds.TryGetValue(objective.FeatureKey, out var sourceId))
                    db.AddIctScenarioObjective(new(entity.Id, sequence++, objective.Price, sourceId));
            foreach (var reference in detected.FeatureReferences.Distinct())
                if (featureIds.TryGetValue(reference.FeatureKey, out var referenceId))
                    db.AddIctScenarioFeatureReference(new(entity.Id, referenceId, reference.Role));
        }
        foreach (var detected in result.Outcomes)
            if (scenarioIds.TryGetValue(detected.ScenarioKey, out var scenarioId))
                db.AddIctScenarioOutcome(new(scenarioId, detected.TriggeredAtUtc,
                    detected.FirstTargetHitAtUtc, detected.InvalidationHitAtUtc,
                    detected.MaximumFavorableExcursion, detected.MaximumAdverseExcursion,
                    detected.Status, clock.UtcNow));
        foreach (var warning in result.Warnings)
            db.AddIctAnalysisWarning(new(run.Id, warning.Code, warning.Message,
                warning.FromUtc, warning.ToUtc, clock.UtcNow));
        run.Complete(result.Features.Count, result.Warnings.Count, clock.UtcNow);
        await db.MarkIctMarketAiAnalysesStaleForRecalculationAsync(run, clock.UtcNow, cancellationToken);
        await db.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IctPagedResult<IctFeatureModel>> GetFeaturesAsync(Guid analysisId,
        IctFeatureType? featureType, IctDirection? direction, MarketTimeframe? timeframe,
        DateTimeOffset? from, DateTimeOffset? toInclusive, IctFeatureState? state, int page,
        int pageSize, CancellationToken cancellationToken)
    {
        EnsurePage(page, pageSize);
        if (!await OwnsAnalysisAsync(analysisId, cancellationToken))
            throw Validation("ICT_ANALYSIS_NOT_FOUND", "The ICT analysis was not found.", MarketDataErrorKind.NotFound);
        var values = await db.ListIctFeaturesAsync(analysisId, featureType, direction, timeframe,
            from, toInclusive, state, page, Math.Min(pageSize, configuration.MaximumQueryPageSize), cancellationToken);
        return new(values.Items.Select(MapSummary).ToArray(), page,
            Math.Min(pageSize, configuration.MaximumQueryPageSize), values.TotalCount);
    }

    public async Task<IctFeatureModel?> GetFeatureAsync(Guid featureId, CancellationToken cancellationToken)
    {
        var value = await db.FindIctFeatureAsync(featureId, true, cancellationToken);
        return value is null || value.IctAnalysisRun?.RequestedByUserId != currentUser.UserId
            ? null : MapDetails(value);
    }

    public async Task<IctPagedResult<IctScenarioModel>> GetScenariosAsync(Guid analysisId,
        DateTimeOffset? from, DateTimeOffset? toInclusive, IctDirection? direction, IctScenarioState? state,
        int? minimumScore, string? modelCode, string? sessionCode, DayOfWeek? weekday,
        bool? htfAligned, bool? smtPresent, bool? fvgPresent, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        EnsurePage(page, pageSize);
        if (!await OwnsAnalysisAsync(analysisId, cancellationToken))
            throw Validation("ICT_ANALYSIS_NOT_FOUND", "The ICT analysis was not found.", MarketDataErrorKind.NotFound);
        var actualSize = Math.Min(pageSize, configuration.MaximumQueryPageSize);
        var values = await db.ListIctScenariosAsync(analysisId, from, toInclusive, direction, state,
            minimumScore, modelCode?.Trim().ToUpperInvariant(), sessionCode?.Trim(), weekday,
            htfAligned, smtPresent, fvgPresent, page, actualSize, cancellationToken);
        return new(values.Items.Select(MapScenario).ToArray(), page, actualSize, values.TotalCount);
    }

    public async Task<IctScenarioPerformanceModel?> GetPerformanceAsync(Guid analysisId,
        CancellationToken cancellationToken)
    {
        if (!await OwnsAnalysisAsync(analysisId, cancellationToken)) return null;
        var outcomes = await db.ListIctScenarioOutcomesAsync(analysisId, cancellationToken);
        var triggered = outcomes.Where(value => value.TriggeredAtUtc is not null).ToArray();
        return new(outcomes.Count, triggered.Length,
            outcomes.Count(value => value.Status == IctScenarioOutcomeStatus.TargetReached),
            outcomes.Count(value => value.Status == IctScenarioOutcomeStatus.Invalidated),
            outcomes.Count(value => value.Status == IctScenarioOutcomeStatus.Ambiguous),
            outcomes.Count(value => value.Status == IctScenarioOutcomeStatus.NotTriggered),
            Average(triggered.Select(value => value.MaximumFavorableExcursion)),
            Average(triggered.Select(value => value.MaximumAdverseExcursion)));
    }

    public async Task<IctMarketContext?> GetContextAsync(string symbol, DateTimeOffset timestamp,
        CancellationToken cancellationToken)
    {
        var root = MarketInstrumentCatalogService.NormalizeRoot(symbol);
        var run = await db.FindLatestIctAnalysisAtAsync(root, timestamp, currentUser.UserId,
            cancellationToken); if (run is null) return null;
        var result = await db.ListIctFeaturesAsync(run.Id, null, null, null, null, timestamp,
            null, 1, 5000, cancellationToken);
        var visible = result.Items.Where(value => (value.ConfirmedAtUtc ?? value.DetectedAtUtc) <= timestamp
            && (value.InvalidatedAtUtc is null || value.InvalidatedAtUtc > timestamp))
            .Select(value => MapSummary(value) with { State = StateAt(value, timestamp) }).ToArray();
        var scenarioValues = await db.ListIctScenariosAsync(run.Id, null, timestamp, null, null,
            null, null, null, null, null, null, null, 1, 200, cancellationToken);
        var structures = visible.Where(value => value.FeatureType is IctFeatureType.BreakOfStructure
                or IctFeatureType.MarketStructureShift).GroupBy(value => value.Timeframe)
            .Select(group => group.OrderByDescending(value => value.ConfirmedAtUtc).First())
            .Select(value => new IctStructureContext(value.Timeframe,
                value.Direction == IctDirection.Bullish ? IctStructureState.Bullish : IctStructureState.Bearish,
                value.Id)).OrderByDescending(value => (int)value.Timeframe).ToArray();
        var product = await db.FindFuturesProductAsync(root, false, cancellationToken);
        var currentBar = product is null ? null : (await db.ListMarketBarsAsync(product.Id, null,
                MarketTimeframe.OneMinute, timestamp.AddMinutes(-2), timestamp.AddTicks(1), 3, cancellationToken))
            .Where(value => value.CloseTimeUtc <= timestamp).OrderByDescending(value => value.CloseTimeUtc).FirstOrDefault();
        var location = visible.Where(value => currentBar is not null && value.PriceLow is not null
                && value.PriceHigh is not null && currentBar.Close >= value.PriceLow && currentBar.Close <= value.PriceHigh
                && value.FeatureType is IctFeatureType.Premium or IctFeatureType.Discount or IctFeatureType.Equilibrium)
            .OrderByDescending(value => value.DetectedAtUtc).Select(value => value.FeatureType switch
            { IctFeatureType.Premium => IctPriceLocation.Premium, IctFeatureType.Discount => IctPriceLocation.Discount,
                _ => IctPriceLocation.Equilibrium }).FirstOrDefault();
        var hasLocation = currentBar is not null && visible.Any(value => value.PriceLow is not null
            && value.PriceHigh is not null && currentBar.Close >= value.PriceLow && currentBar.Close <= value.PriceHigh
            && value.FeatureType is IctFeatureType.Premium or IctFeatureType.Discount or IctFeatureType.Equilibrium);
        return new(root, timestamp, SessionAt(timestamp), structures,
            visible.Where(value => IsLiquidity(value.FeatureType)).ToArray(),
            visible.Where(value => value.FeatureType is IctFeatureType.LiquiditySweep
                    or IctFeatureType.AsiaHighSweep or IctFeatureType.AsiaLowSweep
                    or IctFeatureType.LondonHighSweep or IctFeatureType.LondonLowSweep)
                .Where(value => value.DetectedAtUtc >= timestamp.AddHours(-6)).ToArray(),
            visible.Where(value => value.FeatureType is IctFeatureType.FairValueGap or IctFeatureType.InverseFairValueGap).ToArray(),
            visible.Where(value => value.FeatureType is IctFeatureType.OrderBlock or IctFeatureType.Breaker).ToArray(),
            hasLocation ? location : null,
            visible.Where(value => value.FeatureType == IctFeatureType.SmtDivergence
                && value.DetectedAtUtc >= timestamp.AddHours(-6)).ToArray(),
            scenarioValues.Items.Select(MapScenario).ToArray());
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>>> LoadBarsAsync(
        IctAnalysisRequest request, CancellationToken cancellationToken)
    {
        var output = new Dictionary<string, IReadOnlyList<IctAnalysisBar>>(StringComparer.OrdinalIgnoreCase);
        var openGaps = await db.ListMarketDataGapsAsync(MarketDataGapStatus.Open, 10_000, cancellationToken);
        foreach (var root in new[] { "NQ", "ES", "YM" })
        {
            var product = await db.FindFuturesProductAsync(root, false, cancellationToken); if (product is null) continue;
            var contracts = await db.ListFuturesContractsAsync(product.Id, request.From, request.To,
                false, false, cancellationToken);
            if (contracts.Count == 0) continue;
            var rolls = await db.ListFuturesContractRollsAsync(product.Id, FuturesRollRule.Volume,
                null, request.To, cancellationToken);
            var stored = await db.ListMarketBarsAsync(product.Id, null, MarketTimeframe.OneMinute,
                request.From, request.To, configuration.MaximumBarsPerAnalysis, cancellationToken);
            var selected = stored.Where(bar => bar.QualityStatus != MarketDataQualityStatus.Invalid
                && MarketDataCatalogQueryService.Resolve(contracts, rolls, FuturesRollRule.Volume,
                    bar.OpenTimeUtc).Contract.Id == bar.FuturesContractId).OrderBy(value => value.OpenTimeUtc).ToArray();
            if (selected.Length == 0) continue;
            var rootGaps = openGaps.Where(value => value.FuturesContract!.FuturesProductId == product.Id
                && value.Timeframe == MarketTimeframe.OneMinute && value.ToUtc > request.From && value.FromUtc < request.To).ToArray();
            string? previousContract = null;
            var baseBars = selected.Select(value =>
            {
                var rolled = previousContract is not null && previousContract != value.FuturesContract!.Symbol;
                var hasGap = rootGaps.Any(gap => gap.ToUtc <= value.OpenTimeUtc
                    && gap.ToUtc > value.OpenTimeUtc.AddMinutes(-5));
                var result = new IctAnalysisBar(value.Id, value.FuturesProductId, value.FuturesContractId,
                    root, value.FuturesContract!.Symbol, value.Timeframe, value.OpenTimeUtc,
                    value.CloseTimeUtc, value.Open, value.High, value.Low, value.Close, value.Volume,
                    value.QualityStatus, value.ProviderUpdatedAt, hasGap, rolled);
                previousContract = value.FuturesContract.Symbol; return result;
            }).ToArray();
            var all = new List<IctAnalysisBar>(baseBars);
            foreach (var timeframe in new[] { MarketTimeframe.TwoMinutes, MarketTimeframe.FiveMinutes, MarketTimeframe.FifteenMinutes,
                         MarketTimeframe.OneHour, MarketTimeframe.FourHours })
                all.AddRange(Aggregate(baseBars, timeframe));
            all.AddRange(AggregateTradingDays(baseBars)); all.AddRange(AggregateTradingWeeks(baseBars));
            output[root] = all.OrderBy(value => value.Timeframe).ThenBy(value => value.OpenTimeUtc).ToArray();
        }
        return output;
    }

    private List<IctAnalysisBar> Aggregate(IReadOnlyList<IctAnalysisBar> baseBars,
        MarketTimeframe timeframe)
    {
        var values = baseBars.Select(value => new MarketBarValue(value.FuturesProductId,
            value.FuturesContractId, value.ContractSymbol, value.Timeframe, value.OpenTimeUtc,
            value.CloseTimeUtc, value.Open, value.High, value.Low, value.Close, value.Volume,
            value.QualityStatus)).ToArray();
        var aggregated = new List<IctAnalysisBar>();
        foreach (var contract in values.GroupBy(value => value.FuturesContractId))
        foreach (var value in aggregator.Aggregate(contract.ToArray(), timeframe,
                     new(CandleAlignmentProfile.NewYorkAnalytical)))
        {
            var sources = baseBars.Where(item => item.FuturesContractId == value.FuturesContractId
                && item.OpenTimeUtc >= value.OpenTimeUtc && item.OpenTimeUtc < value.CloseTimeUtc).ToArray();
            if (sources.Length == 0) continue;
            aggregated.Add(new(Guid.Empty, value.FuturesProductId, value.FuturesContractId,
                sources[0].RootSymbol, value.ContractSymbol, timeframe, value.OpenTimeUtc,
                value.CloseTimeUtc, value.Open, value.High, value.Low, value.Close, value.Volume,
                value.QualityStatus, sources.Max(item => item.ProviderUpdatedAt), sources.Any(item => item.HasGapBefore),
                sources.Any(item => item.IsFirstBarAfterRoll), sources.SelectMany(item => item.EvidenceBarIds).Distinct().ToArray()));
        }
        return aggregated;
    }

    private IctAnalysisBar[] AggregateTradingDays(IReadOnlyList<IctAnalysisBar> bars) =>
        AggregateGroups(bars.GroupBy(value => (value.FuturesContractId,
            Date: tradingDayResolver.GetTradingDay(value.OpenTimeUtc, value.RootSymbol).CmeTradingDate)),
            MarketTimeframe.OneDay);

    private IctAnalysisBar[] AggregateTradingWeeks(IReadOnlyList<IctAnalysisBar> bars) =>
        AggregateGroups(bars.GroupBy(value =>
        {
            var date = tradingDayResolver.GetTradingDay(value.OpenTimeUtc, value.RootSymbol).CmeTradingDate;
            var offset = ((int)date.DayOfWeek + 6) % 7;
            return (value.FuturesContractId, Date: date.AddDays(-offset));
        }), MarketTimeframe.OneWeek);

    private static IctAnalysisBar[] AggregateGroups(
        IEnumerable<IGrouping<(Guid FuturesContractId, DateOnly Date), IctAnalysisBar>> groups,
        MarketTimeframe timeframe) => groups.Select(group =>
    {
        var values = group.OrderBy(value => value.OpenTimeUtc).ToArray();
        return new IctAnalysisBar(Guid.Empty, values[0].FuturesProductId, values[0].FuturesContractId,
            values[0].RootSymbol, values[0].ContractSymbol, timeframe, values[0].OpenTimeUtc,
            values[^1].CloseTimeUtc, values[0].Open, values.Max(value => value.High), values.Min(value => value.Low),
            values[^1].Close, values.Sum(value => value.Volume), values.Max(value => value.QualityStatus),
            values.Max(value => value.ProviderUpdatedAt), values.Any(value => value.HasGapBefore),
            values.Any(value => value.IsFirstBarAfterRoll), values.SelectMany(value => value.EvidenceBarIds).Distinct().ToArray());
    }).OrderBy(value => value.OpenTimeUtc).ToArray();

    private void ValidateRequest(IctAnalysisRequest request)
    {
        configuration.Validate();
        if (request.To <= request.From) throw Validation("ICT_INVALID_RANGE", "The ICT analysis range is invalid.");
        if (request.BaseTimeframe != MarketTimeframe.OneMinute)
            throw Validation("ICT_INVALID_BASE_TIMEFRAME", "TradingCoach ICT rule set v1 requires canonical one-minute base bars.");
        if (!request.ConfigurationVersion.Equals(configuration.Version, StringComparison.Ordinal))
            throw Validation("ICT_CONFIGURATION_NOT_FOUND", $"ICT configuration '{request.ConfigurationVersion}' is unavailable.", MarketDataErrorKind.NotFound);
        if (request.To - request.From > TimeSpan.FromMinutes(configuration.MaximumBarsPerAnalysis))
            throw Validation("ICT_RANGE_TOO_LARGE", "The ICT analysis range exceeds the configured canonical-bar limit.");
    }

    private static void EnsurePage(int page, int pageSize)
    {
        if (page < 1 || pageSize < 1) throw Validation("ICT_INVALID_PAGINATION", "Page and pageSize must be positive.");
    }

    internal static IctAnalysisRunModel Map(IctAnalysisRun value) => new(value.Id, value.RootSymbol,
        value.FuturesContractId, value.FromUtc, value.ToUtc, value.BaseTimeframe,
        value.ConfigurationVersion, value.Status, value.MarketDataInputHash, value.AnalysisInputHash,
        value.FeatureCount, value.WarningCount, value.ProcessedBarCount, value.TotalBarCount,
        value.IsStale, value.StaleSince, value.StaleReason, value.ErrorCode, value.SafeFailureReason,
        value.StartedAt, value.CompletedAt, value.CreatedAt, value.Warnings.OrderBy(item => item.CreatedAt)
            .Select(item => new IctAnalysisWarningModel(item.Code, item.Message, item.FromUtc, item.ToUtc)).ToArray());

    private static IctFeatureModel MapSummary(IctFeature value) => new(value.Id, value.IctAnalysisRunId,
        value.RootSymbol, value.ContractSymbol, value.FeatureType, value.Timeframe, value.Direction,
        value.DetectedAtUtc, value.ConfirmedAtUtc, value.InvalidatedAtUtc, value.Price, value.PriceLow,
        value.PriceHigh, value.State, value.Strength, value.AlgorithmCode, value.AlgorithmVersion,
        value.EvidenceJson, [], [], []);

    private static IctFeatureModel MapDetails(IctFeature value) => new(value.Id, value.IctAnalysisRunId,
        value.RootSymbol, value.ContractSymbol, value.FeatureType, value.Timeframe, value.Direction,
        value.DetectedAtUtc, value.ConfirmedAtUtc, value.InvalidatedAtUtc, value.Price, value.PriceLow,
        value.PriceHigh, value.State, value.Strength, value.AlgorithmCode, value.AlgorithmVersion,
        value.EvidenceJson, value.BarReferences.OrderBy(item => item.MarketBar!.OpenTimeUtc).Select(item =>
            new IctEvidenceBarModel(item.MarketBarId, item.Role, item.MarketBar!.FuturesContract!.Symbol,
                item.MarketBar.OpenTimeUtc, item.MarketBar.Open, item.MarketBar.High,
                item.MarketBar.Low, item.MarketBar.Close)).ToArray(),
        value.SourceReferences.Select(item => new IctSourceFeatureModel(item.SourceFeatureId,
            item.SourceFeature!.FeatureType, item.Role)).ToArray(),
        value.ScenarioReferences.Select(item => item.IctScenarioId).Distinct().ToArray());

    private static IctFeatureState StateAt(IctFeature value, DateTimeOffset timestamp)
    {
        if (value.InvalidatedAtUtc is not null && value.InvalidatedAtUtc <= timestamp)
            return IctFeatureState.Invalidated;
        if (value.State is not (IctFeatureState.Mitigated or IctFeatureState.Invalidated))
            return value.State;
        try
        {
            using var document = JsonDocument.Parse(value.EvidenceJson);
            foreach (var propertyName in new[] { "partialAtUtc", "touchedAtUtc" })
                if (document.RootElement.TryGetProperty(propertyName, out var property)
                    && property.ValueKind == JsonValueKind.String
                    && property.TryGetDateTimeOffset(out var transitionAt) && transitionAt <= timestamp)
                    return IctFeatureState.Mitigated;
        }
        catch (JsonException)
        {
            // Evidence is already schema-validated at write time; a legacy payload safely falls back to confirmed.
        }
        return IctFeatureState.Confirmed;
    }

    private static IctScenarioModel MapScenario(IctScenario value) => new(value.Id,
        value.IctAnalysisRunId, value.RootSymbol, value.EvaluatedAtUtc, value.Type, value.Direction,
        value.Score, value.EntryZoneLow, value.EntryZoneHigh, value.InvalidationPrice, value.State,
        value.RuleSetVersion, value.ModelCode, value.InvalidationRuleCode, value.InvalidationFeatureId,
        value.SessionCode, value.HtfAligned, value.SmtPresent, value.FvgPresent,
        value.Factors.OrderBy(item => item.RuleCode).Select(item => new IctScenarioFactorModel(item.RuleCode,
            item.Weight, item.Satisfied, JsonSerializer.Deserialize<Guid[]>(item.EvidenceJson, JsonOptions) ?? [])).ToArray(),
        value.Objectives.OrderBy(item => item.Sequence).Select(item =>
            new IctScenarioObjectiveModel(item.Sequence, item.Price, item.SourceFeatureId)).ToArray());

    private static decimal? Average(IEnumerable<decimal?> values)
    {
        var items = values.Where(value => value is not null).Select(value => value!.Value).ToArray();
        return items.Length == 0 ? null : items.Average();
    }
    private async Task<bool> OwnsAnalysisAsync(Guid analysisId, CancellationToken cancellationToken)
    {
        var run = await db.FindIctAnalysisRunAsync(analysisId, false, cancellationToken);
        return run is not null && run.RequestedByUserId == currentUser.UserId;
    }
    private static string? SessionAt(DateTimeOffset timestamp)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var time = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(timestamp, zone).DateTime);
        return MarketSessionCatalog.Analytical.FirstOrDefault(value => value.CrossesMidnight
                ? time >= value.StartLocal || time < value.EndLocal
                : time >= value.StartLocal && time < value.EndLocal)?.Code;
    }
    private static bool IsLiquidity(IctFeatureType type) => type is IctFeatureType.SwingHigh
        or IctFeatureType.SwingLow or IctFeatureType.EqualHighs or IctFeatureType.EqualLows
        or IctFeatureType.PreviousDayHigh or IctFeatureType.PreviousDayLow
        or IctFeatureType.PreviousWeekHigh or IctFeatureType.PreviousWeekLow
        or IctFeatureType.SessionHigh or IctFeatureType.SessionLow;
    private static MarketDataException Validation(string code, string message,
        MarketDataErrorKind kind = MarketDataErrorKind.Validation) => new(code, message, kind);
}

public sealed partial class IctAnalysisJobProcessor(
    ITradingCoachDbContext db,
    IIctAnalysisService analyses,
    IClock clock,
    IctEngineConfiguration configuration,
    ILogger<IctAnalysisJobProcessor> logger) : IIctAnalysisJobProcessor
{
    public async Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken)
    {
        var run = await db.ClaimNextIctAnalysisRunAsync(workerId, clock.UtcNow,
            configuration.WorkerLeaseDuration, cancellationToken);
        if (run is null) return false;
        try
        {
            await analyses.ExecuteAsync(run.Id, cancellationToken); LogCompleted(logger, run.Id);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            var code = exception is MarketDataException market ? market.ErrorCode : "ICT_ANALYSIS_FAILED";
            var reason = exception is MarketDataException ? exception.Message : "The deterministic ICT analysis could not be completed safely.";
            if (run.AttemptCount < run.MaxAttempts && exception is not MarketDataException { Kind: MarketDataErrorKind.Conflict })
                run.ScheduleRetry(code, reason, clock.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, run.AttemptCount))));
            else run.Fail(code, reason, clock.UtcNow);
            await db.SaveChangesAsync(CancellationToken.None); LogFailed(logger, exception, run.Id, code);
        }
        return true;
    }

    [LoggerMessage(EventId = 3201, Level = LogLevel.Information, Message = "Completed deterministic ICT analysis {AnalysisId}.")]
    private static partial void LogCompleted(ILogger logger, Guid analysisId);
    [LoggerMessage(EventId = 3202, Level = LogLevel.Warning, Message = "Deterministic ICT analysis {AnalysisId} failed with {ErrorCode}.")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid analysisId, string errorCode);
}

public sealed class IctAnalysisStalenessService(ITradingCoachDbContext db) : IIctAnalysisStalenessService
{
    public async Task MarkOverlappingRunsStaleAsync(MarketBar revisedBar, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var count = await db.MarkOverlappingIctAnalysisRunsStaleAsync(revisedBar.OpenTimeUtc,
            now, $"Source market bar {revisedBar.Id:D} was revised.", cancellationToken);
        if (count > 0) await db.SaveChangesAsync(cancellationToken);
    }
}
