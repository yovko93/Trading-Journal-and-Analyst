using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class IctIncrementalAnalysisEngine(
    IIctAnalysisBarLoader barLoader,
    IIctDetectionPipeline detectionPipeline,
    ILiveMarketDataStore store,
    IClock clock,
    IctEngineConfiguration ictSettings,
    LiveMarketDataRuntimeSettings liveSettings) : IIctIncrementalAnalysisEngine, IDisposable
{
    private static readonly string[] Roots = ["NQ", "ES", "YM"];
    private readonly SemaphoreSlim _gate = new(1, 1);
    public LiveIctContextModel? Current { get; private set; }

    public async Task<LiveIctContextModel> UpdateAsync(DateTimeOffset asOfUtc,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var end = asOfUtc.ToUniversalTime();
            var start = end.AddMinutes(-liveSettings.IncrementalIctLookbackBars);
            var bars = await barLoader.LoadBarsAsync(new("NQ", start, end.AddTicks(1),
                MarketTimeframe.OneMinute, ictSettings.Version), cancellationToken);
            var ticks = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            { ["NQ"] = 0.25m, ["ES"] = 0.25m, ["YM"] = 1m };
            var snapshots = (await store.ListLatestDiagnosticSnapshotsAsync(cancellationToken))
                .ToDictionary(value => value.RootSymbol, StringComparer.OrdinalIgnoreCase);
            var smtReady = Roots.All(root => snapshots.TryGetValue(root, out var snapshot)
                && snapshot.IsSmtReady && snapshot.FreshnessStatus == LiveMarketFreshnessStatus.Live);
            var instruments = new List<LiveIctInstrumentContext>();
            var crossMarket = new Dictionary<string, IctDetectedFeature>(StringComparer.Ordinal);
            var globalWarnings = new List<string>();
            foreach (var root in Roots)
            {
                var result = detectionPipeline.Analyze(bars, root, ticks, ictSettings);
                var source = bars.GetValueOrDefault(root) ?? [];
                var latest = source.Where(value => value.Timeframe == MarketTimeframe.OneMinute)
                    .MaxBy(value => value.CloseTimeUtc);
                var freshness = Freshness(root, snapshots.GetValueOrDefault(root));
                var warnings = result.Warnings.Select(value => value.Code.ToString()).Distinct().ToList();
                var features = result.Features.Where(value => value.RootSymbol == root
                        && value.DetectedAtUtc >= start).OrderBy(value => value.DetectedAtUtc).TakeLast(500).ToArray();
                foreach (var smt in result.Features.Where(value => value.FeatureType == IctFeatureType.SmtDivergence))
                    crossMarket[smt.Key] = smt;
                if (!smtReady)
                {
                    warnings.Add("SMT_COMPARISON_INCOMPLETE");
                    globalWarnings.Add("SMT_COMPARISON_INCOMPLETE");
                }
                instruments.Add(new(root, latest?.CloseTimeUtc, latest?.ContractSymbol,
                    features, result.Scenarios.Where(value => value.RootSymbol == root)
                        .OrderBy(value => value.EvaluatedAtUtc).TakeLast(100).ToArray(),
                    freshness, warnings.Distinct(StringComparer.Ordinal).ToArray()));
            }
            Current = new(end, instruments, smtReady,
                smtReady ? crossMarket.Values.OrderBy(value => value.DetectedAtUtc).ToArray() : [],
                globalWarnings.Distinct(StringComparer.Ordinal).ToArray());
            return Current;
        }
        finally { _gate.Release(); }
    }

    private LiveMarketFreshness Freshness(string root,
        Domain.Entities.LiveMarketDataDiagnosticSnapshot? snapshot)
    {
        if (snapshot is null)
            return new(root, null, null, null, null, null, null, null, null,
                liveSettings.Enabled ? LiveConnectionState.Stopped : LiveConnectionState.Disabled,
                LiveMarketFreshnessStatus.Disconnected, false, "NO_LIVE_DIAGNOSTIC");
        var now = clock.UtcNow;
        return new(root, snapshot.LastProviderEventUtc, snapshot.LastProviderReceiveUtc, snapshot.LastGatewaySendUtc,
            snapshot.LastLocalReceiveUtc, snapshot.LastFinalizedBarUtc,
            Age(snapshot.LastProviderEventUtc), null, Age(snapshot.LastFinalizedBarUtc),
            snapshot.ConnectionState, snapshot.FreshnessStatus,
            snapshot.FreshnessStatus == LiveMarketFreshnessStatus.Live,
            snapshot.FreshnessReason);
        decimal? Age(DateTimeOffset? value) => value is null
            ? null : Math.Max(0m, (decimal)(now - value.Value).TotalMilliseconds);
    }

    public void Dispose() => _gate.Dispose();
}
