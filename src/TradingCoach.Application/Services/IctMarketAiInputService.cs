using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

internal sealed class IctMarketAiInputService(
    ITradingCoachDbContext db,
    ICurrentUser currentUser,
    ITradingDayResolver tradingDayResolver,
    IIctAnalysisService ictAnalyses,
    IIctMarketAiPromptCatalog promptCatalog,
    IClock clock,
    IctMarketAiRuntimeSettings settings) : IIctMarketAiInputService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
    };
    private static readonly string[] Symbols = ["NQ", "ES", "YM"];
    private static readonly HashSet<IctFeatureType> LiquidityTypes =
    [
        IctFeatureType.SwingHigh, IctFeatureType.SwingLow, IctFeatureType.EqualHighs,
        IctFeatureType.EqualLows, IctFeatureType.PreviousDayHigh, IctFeatureType.PreviousDayLow,
        IctFeatureType.PreviousWeekHigh, IctFeatureType.PreviousWeekLow,
        IctFeatureType.SessionHigh, IctFeatureType.SessionLow,
    ];

    public Task<IctMarketAiInputPreview> PreviewAsync(DateTimeOffset asOfUtc,
        WeeklyReviewAiOutputLanguage language, CancellationToken cancellationToken) =>
        PreviewForUserAsync(UserId(), asOfUtc, language, cancellationToken);

    public async Task<IctMarketAiInputPreview> PreviewForUserAsync(Guid userId, DateTimeOffset asOfUtc,
        WeeklyReviewAiOutputLanguage language, CancellationToken cancellationToken)
    {
        if (asOfUtc.Offset != TimeSpan.Zero) asOfUtc = asOfUtc.ToUniversalTime();
        if (asOfUtc > clock.UtcNow.AddMinutes(1))
            throw Request("ICT_AS_OF_IN_FUTURE", "AsOfUtc cannot be in the future.");

        var prompt = promptCatalog.Resolve(settings.PromptVersion, settings.OutputSchemaVersion);
        var contexts = new Dictionary<string, IctAiMarketContextInput>(StringComparer.Ordinal);
        var runs = new List<IctAnalysisRun>(3);
        var preparing = new List<string>();
        foreach (var symbol in Symbols)
        {
            var runSummary = await db.FindLatestIctAnalysisAtAsync(symbol, asOfUtc, userId, cancellationToken)
                ;
            if (runSummary is null)
            {
                var active = await db.FindActiveIctAnalysisAtAsync(symbol, asOfUtc, userId, cancellationToken);
                if (active is null)
                {
                    var queued = await ictAnalyses.QueueAsync(new(symbol, asOfUtc.AddDays(-7), asOfUtc,
                        MarketTimeframe.OneMinute, IctEngineConfiguration.CurrentVersion), cancellationToken);
                    if (queued.Status is IctAnalysisRunStatus.Completed or IctAnalysisRunStatus.CompletedWithWarnings)
                        runSummary = await db.FindLatestIctAnalysisAtAsync(symbol, asOfUtc, userId,
                            cancellationToken);
                    else preparing.Add(symbol);
                }
                else preparing.Add(symbol);
            }
            if (runSummary is null) continue;
            var run = await db.FindIctAnalysisRunForAiAsync(runSummary.Id, cancellationToken)
                ?? throw Request("ICT_CONTEXT_NOT_AVAILABLE", $"The {symbol} ICT context is unavailable.",
                    IctMarketAiRequestErrorKind.Conflict);
            if (run.IsStale || run.FromUtc > asOfUtc || run.ToUtc < asOfUtc)
                throw Request("ICT_ANALYSIS_STALE", $"The {symbol} ICT source is stale or does not cover AsOfUtc.",
                    IctMarketAiRequestErrorKind.Conflict);
            if (!run.ConfigurationVersion.Equals(IctEngineConfiguration.CurrentVersion, StringComparison.Ordinal))
                throw Request("ICT_CONTEXT_NOT_AVAILABLE", $"The {symbol} ICT configuration is unsupported.",
                    IctMarketAiRequestErrorKind.Conflict);
            contexts[symbol] = await BuildContextAsync(run, asOfUtc, cancellationToken);
            runs.Add(run);
        }
        if (preparing.Count > 0)
            throw Request("ICT_CONTEXT_NOT_READY",
                $"Deterministic ICT context was queued for {string.Join(", ", preparing)}. Retry preview after the Worker completes it.",
                IctMarketAiRequestErrorKind.Conflict);

        var versions = runs.Select(value => value.ConfigurationVersion).Distinct(StringComparer.Ordinal).ToArray();
        if (versions.Length != 1)
            throw Request("ICT_CONFIGURATION_MISMATCH", "NQ, ES, and YM must use the same ICT configuration.",
                IctMarketAiRequestErrorKind.Conflict);

        var allFeatures = contexts.Values.SelectMany(value => value.Features).ToArray();
        var smt = allFeatures.Where(value => value.FeatureType == nameof(IctFeatureType.SmtDivergence))
            .OrderBy(value => value.DetectedAtUtc).ThenBy(value => value.FeatureId)
            .Select(value => ParseSmt(runs, value)).Where(value => value is not null)
            .Cast<IctAiSmtEvidence>().ToArray();
        var structureDirections = contexts.Values.SelectMany(value => value.Structures
                .Where(item => item.Timeframe is nameof(MarketTimeframe.OneDay)
                    or nameof(MarketTimeframe.FourHours) or nameof(MarketTimeframe.OneHour)))
            .Select(value => value.Direction).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var crossWarnings = contexts.Values.SelectMany(value => value.Warnings)
            .Where(value => value.Code is nameof(IctWarningCode.ContractRollBoundary)
                or nameof(IctWarningCode.MarketDataGap) or nameof(IctWarningCode.MissingComparableSmtInstrument))
            .Select(value => value.Code).Distinct(StringComparer.Ordinal).Order().ToArray();
        var cross = new IctAiCrossMarketContextInput
        {
            OverallHtfAlignment = structureDirections.Length switch
            {
                0 => "insufficient_data",
                1 => structureDirections[0].ToLowerInvariant(),
                _ => "mixed",
            },
            RecentSmt = smt,
            ComparableStructuralReferenceIds = smt.SelectMany(value => value.SourceFeatureIds)
                .Distinct().Order().ToArray(),
            Warnings = crossWarnings,
        };
        var warnings = contexts.Values.SelectMany(value => value.Warnings).ToArray();
        var input = new IctDailyMarketAnalysisInput
        {
            AsOfUtc = asOfUtc,
            Nq = contexts["NQ"], Es = contexts["ES"], Ym = contexts["YM"],
            CrossMarket = cross,
            IctConfigurationVersion = versions[0],
            NqDataComplete = contexts["NQ"].DataComplete,
            EsDataComplete = contexts["ES"].DataComplete,
            YmDataComplete = contexts["YM"].DataComplete,
            HasCriticalDataGap = warnings.Any(value => value.Code == nameof(IctWarningCode.MarketDataGap)),
            HasRollAmbiguity = warnings.Any(value => value.Code == nameof(IctWarningCode.ContractRollBoundary)),
            HasIncompleteSession = warnings.Any(value => value.Code is nameof(IctWarningCode.MissingSessionBars)
                or nameof(IctWarningCode.UnknownHolidaySchedule)),
        };
        var json = JsonSerializer.Serialize(input, JsonOptions);
        var aiHash = Hash(json, asOfUtc.ToString("O"), prompt.PromptVersion, prompt.PromptHash,
            prompt.OutputSchemaVersion, prompt.OutputSchemaHash, settings.Model, language.ToString());
        var analysisKey = Hash(asOfUtc.ToString("O"), aiHash, prompt.PromptVersion,
            prompt.OutputSchemaVersion, settings.Model, language.ToString());
        return new(asOfUtc, runs.OrderBy(value => Array.IndexOf(Symbols, value.RootSymbol)).Select(value =>
                new IctMarketAiSourcePreview(value.Id, value.RootSymbol, value.MarketDataInputHash,
                    value.AnalysisInputHash)).ToArray(), versions[0], allFeatures.Length,
            contexts.Values.Sum(value => value.Scenarios.Count),
            warnings.Select(value => $"{value.Code}: {value.Message}").Distinct().Order().ToArray(),
            json, aiHash, analysisKey, prompt.PromptVersion, prompt.PromptHash,
            prompt.OutputSchemaVersion, prompt.OutputSchemaHash, settings.Model, language,
            Encoding.UTF8.GetByteCount(json));
    }

    private async Task<IctAiMarketContextInput> BuildContextAsync(IctAnalysisRun run,
        DateTimeOffset asOfUtc, CancellationToken cancellationToken)
    {
        var visibleEntities = run.Features
            .Where(value => value.RootSymbol == run.RootSymbol && value.DetectedAtUtc <= asOfUtc)
            .OrderByDescending(value => Priority(value, asOfUtc))
            .ThenByDescending(value => value.ConfirmedAtUtc ?? value.DetectedAtUtc)
            .ThenBy(value => value.FeatureType).ThenBy(value => value.Id)
            .Take(settings.MaximumFeaturesPerInstrument).ToArray();
        var visibleIds = visibleEntities.Select(value => value.Id).ToHashSet();
        var features = visibleEntities.Select(value => new IctAiFeatureEvidence
        {
            FeatureId = value.Id,
            FeatureType = value.FeatureType.ToString(), Symbol = value.RootSymbol,
            Timeframe = value.Timeframe.ToString(), Direction = value.Direction.ToString(),
            DetectedAtUtc = value.DetectedAtUtc,
            ConfirmedAtUtc = value.ConfirmedAtUtc <= asOfUtc ? value.ConfirmedAtUtc : null,
            Price = value.Price, PriceLow = value.PriceLow, PriceHigh = value.PriceHigh,
            State = FeatureStateAt(value, asOfUtc).ToString(),
            SourceFeatureIds = value.SourceReferences.Select(item => item.SourceFeatureId)
                .Where(visibleIds.Contains).Distinct().Order().ToArray(),
        }).OrderBy(value => value.DetectedAtUtc).ThenBy(value => value.FeatureType, StringComparer.Ordinal)
            .ThenBy(value => value.FeatureId).ToArray();
        var scenarios = run.Scenarios.Where(value => value.EvaluatedAtUtc <= asOfUtc)
            .Select(value => (Entity: value, State: ScenarioStateAt(value, asOfUtc)))
            .Where(value => value.State is IctScenarioState.Watching or IctScenarioState.Eligible
                or IctScenarioState.Triggered)
            .OrderByDescending(value => value.State == IctScenarioState.Eligible)
            .ThenByDescending(value => value.Entity.Score).ThenByDescending(value => value.Entity.EvaluatedAtUtc)
            .ThenBy(value => value.Entity.Id).Take(settings.MaximumScenariosPerInstrument)
            .Select(value => new IctAiScenarioEvidence
            {
                ScenarioId = value.Entity.Id, Symbol = value.Entity.RootSymbol,
                EvaluatedAtUtc = value.Entity.EvaluatedAtUtc, Type = value.Entity.Type.ToString(),
                Direction = value.Entity.Direction.ToString(), State = value.State.ToString(),
                ConfluenceScore = value.Entity.Score, ModelCode = value.Entity.ModelCode,
                EntryZoneLow = value.Entity.EntryZoneLow, EntryZoneHigh = value.Entity.EntryZoneHigh,
                InvalidationPrice = value.Entity.InvalidationPrice,
                Objectives = value.Entity.Objectives.OrderBy(item => item.Sequence)
                    .Where(item => visibleIds.Contains(item.SourceFeatureId))
                    .Select(item => new IctAiScenarioObjectiveEvidence(item.Price, item.SourceFeatureId)).ToArray(),
                Factors = value.Entity.Factors.OrderBy(item => item.RuleCode).Select(item =>
                    new IctAiScenarioFactorEvidence(item.RuleCode, item.Weight, item.Satisfied,
                        ParseIds(item.EvidenceJson).Where(visibleIds.Contains).Order().ToArray())).ToArray(),
                EvidenceFeatureIds = value.Entity.FeatureReferences.Select(item => item.IctFeatureId)
                    .Concat(value.Entity.Factors.SelectMany(item => ParseIds(item.EvidenceJson)))
                    .Where(visibleIds.Contains).Distinct().Order().ToArray(),
                InvalidationRuleCode = value.Entity.InvalidationRuleCode,
                InvalidationFeatureId = value.Entity.InvalidationFeatureId is Guid id && visibleIds.Contains(id)
                    ? id : null,
            }).OrderBy(value => value.EvaluatedAtUtc).ThenBy(value => value.ScenarioId).ToArray();
        var latestBar = await db.FindLatestMarketBarAtAsync(run.RootSymbol, asOfUtc, cancellationToken);
        var structures = features.Where(value => value.FeatureType is nameof(IctFeatureType.BreakOfStructure)
                or nameof(IctFeatureType.MarketStructureShift))
            .Where(value => value.Timeframe is nameof(MarketTimeframe.OneDay) or nameof(MarketTimeframe.FourHours)
                or nameof(MarketTimeframe.OneHour) or nameof(MarketTimeframe.FifteenMinutes)
                or nameof(MarketTimeframe.FiveMinutes))
            .GroupBy(value => value.Timeframe).Select(group => group.OrderByDescending(value => value.ConfirmedAtUtc
                    ?? value.DetectedAtUtc).ThenByDescending(value => value.FeatureId).First())
            .Select(value => new IctAiStructureEvidence(value.Timeframe, value.Direction, value.FeatureId))
            .OrderBy(value => TimeframeOrder(value.Timeframe)).ToArray();
        var warnings = run.Warnings.Where(value => (value.FromUtc is null || value.FromUtc <= asOfUtc)
                && (value.ToUtc is null || value.ToUtc >= run.FromUtc))
            .OrderBy(value => value.Code).ThenBy(value => value.FromUtc)
            .Select(value => new IctAiDataWarning(value.Code.ToString(), value.Message,
                value.FromUtc, value.ToUtc)).ToArray();
        var critical = warnings.Any(value => value.Code is nameof(IctWarningCode.MarketDataGap)
            or nameof(IctWarningCode.ContractRollBoundary) or nameof(IctWarningCode.MissingSessionBars)
            or nameof(IctWarningCode.UnknownHolidaySchedule));
        return new()
        {
            SourceIctAnalysisRunId = run.Id, RootSymbol = run.RootSymbol,
            AnalyticalContract = latestBar?.FuturesContract?.Symbol
                ?? visibleEntities.Select(value => value.ContractSymbol).FirstOrDefault() ?? "UNKNOWN",
            TradingDate = tradingDayResolver.GetTradingDay(asOfUtc, run.RootSymbol).CmeTradingDate,
            AsOfUtc = asOfUtc, Session = SessionAt(asOfUtc), CurrentPrice = latestBar?.Close,
            Structures = structures, Features = features, Scenarios = scenarios,
            Warnings = warnings, DataComplete = !critical && latestBar is not null,
        };
    }

    private static IctAiSmtEvidence? ParseSmt(IReadOnlyList<IctAnalysisRun> runs,
        IctAiFeatureEvidence evidence)
    {
        var entity = runs.SelectMany(value => value.Features).FirstOrDefault(value => value.Id == evidence.FeatureId);
        if (entity is null) return null;
        try
        {
            using var document = JsonDocument.Parse(entity.EvidenceJson);
            var root = document.RootElement;
            var leader = root.TryGetProperty("leaderInstrument", out var leaderElement)
                ? leaderElement.GetString() ?? string.Empty : string.Empty;
            var nonConfirming = root.TryGetProperty("nonConfirmingInstruments", out var values)
                && values.ValueKind == JsonValueKind.Array
                ? values.EnumerateArray().Select(value => value.GetString()).Where(value => value is not null)
                    .Cast<string>().Order(StringComparer.Ordinal).ToArray() : [];
            return new(evidence.FeatureId, evidence.Direction, leader, nonConfirming,
                evidence.SourceFeatureIds);
        }
        catch (JsonException) { return null; }
    }

    private static int Priority(IctFeature value, DateTimeOffset asOfUtc) => FeatureStateAt(value, asOfUtc) switch
    {
        IctFeatureState.Invalidated or IctFeatureState.Expired => 0,
        _ when LiquidityTypes.Contains(value.FeatureType) => 4,
        _ when value.FeatureType is IctFeatureType.MarketStructureShift or IctFeatureType.BreakOfStructure
            or IctFeatureType.ChangeInStateOfDelivery or IctFeatureType.LiquiditySweep
            or IctFeatureType.SmtDivergence => 5,
        _ => 3,
    };

    internal static IctFeatureState FeatureStateAt(IctFeature value, DateTimeOffset asOfUtc)
    {
        if (value.ConfirmedAtUtc is not null && value.ConfirmedAtUtc > asOfUtc) return IctFeatureState.Detected;
        if (value.InvalidatedAtUtc is not null && value.InvalidatedAtUtc <= asOfUtc)
            return IctFeatureState.Invalidated;
        if (value.State is not (IctFeatureState.Mitigated or IctFeatureState.Invalidated)) return value.State;
        try
        {
            using var document = JsonDocument.Parse(value.EvidenceJson);
            foreach (var name in new[] { "partialAtUtc", "touchedAtUtc", "mitigatedAtUtc" })
                if (document.RootElement.TryGetProperty(name, out var property)
                    && property.ValueKind == JsonValueKind.String
                    && property.TryGetDateTimeOffset(out var at) && at <= asOfUtc)
                    return IctFeatureState.Mitigated;
        }
        catch (JsonException) { }
        return value.ConfirmedAtUtc is null ? IctFeatureState.Detected : IctFeatureState.Confirmed;
    }

    internal static IctScenarioState ScenarioStateAt(IctScenario value, DateTimeOffset asOfUtc,
        IctScenarioOutcome? outcomeOverride = null)
    {
        if (value.State is IctScenarioState.Watching or IctScenarioState.NoTrade) return value.State;
        var outcome = outcomeOverride ?? value.Outcome;
        if (outcome?.InvalidationHitAtUtc <= asOfUtc) return IctScenarioState.Invalidated;
        if (outcome?.FirstTargetHitAtUtc <= asOfUtc) return IctScenarioState.Completed;
        if (outcome?.TriggeredAtUtc <= asOfUtc) return IctScenarioState.Triggered;
        return IctScenarioState.Eligible;
    }

    private static Guid[] ParseIds(string json)
    {
        try { return JsonSerializer.Deserialize<Guid[]>(json, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }

    private static string SessionAt(DateTimeOffset timestamp)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var time = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(timestamp, zone).DateTime);
        return MarketSessionCatalog.Analytical.FirstOrDefault(value => value.CrossesMidnight
            ? time >= value.StartLocal || time < value.EndLocal
            : time >= value.StartLocal && time < value.EndLocal)?.Code ?? "OutsideDefinedSession";
    }

    private static int TimeframeOrder(string value) => value switch
    {
        nameof(MarketTimeframe.OneDay) => 0, nameof(MarketTimeframe.FourHours) => 1,
        nameof(MarketTimeframe.OneHour) => 2, nameof(MarketTimeframe.FifteenMinutes) => 3,
        nameof(MarketTimeframe.FiveMinutes) => 4, _ => 9,
    };

    private static string Hash(params string[] values)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var value in values)
        {
            var bytes = Encoding.UTF8.GetBytes(value);
            hash.AppendData(BitConverter.GetBytes(bytes.Length));
            hash.AppendData(bytes);
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private Guid UserId() => currentUser.IsAuthenticated ? currentUser.UserId
        : throw new UnauthenticatedUserException();
    private static IctMarketAiRequestException Request(string code, string message,
        IctMarketAiRequestErrorKind kind = IctMarketAiRequestErrorKind.Validation) => new(code, message, kind);
}
