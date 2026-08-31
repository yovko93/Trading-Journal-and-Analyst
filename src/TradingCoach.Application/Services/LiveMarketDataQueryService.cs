using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class LiveMarketDataQueryService(
    ILiveMarketDataStore store,
    IMarketBarQueryService bars,
    ILiveCandleBuilder candleBuilder,
    IIctIncrementalAnalysisEngine incrementalIct,
    IClock clock,
    LiveMarketDataRuntimeSettings settings) : ILiveMarketDataQueryService
{
    private const string LeaseName = "databento-live-nq-es-ym";

    public async Task<LiveMarketDataStatusModel> GetStatusAsync(CancellationToken cancellationToken)
    {
        var sessions = await store.ListRecentSessionsAsync(10, cancellationToken);
        var session = sessions.Count == 0 ? null : sessions[0];
        var snapshots = await store.ListLatestDiagnosticSnapshotsAsync(cancellationToken);
        var cursors = await store.ListCursorsAsync(settings.Provider, settings.Dataset,
            settings.Schema, cancellationToken);
        var cursorByRoot = cursors.GroupBy(value => value.RootSymbol, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(value => value.Key, value => value.MaxBy(item => item.LastTsEvent.Value)!,
                StringComparer.OrdinalIgnoreCase);
        var instruments = snapshots.Select(snapshot =>
        {
            cursorByRoot.TryGetValue(snapshot.RootSymbol, out var cursor);
            var freshness = new LiveMarketFreshness(snapshot.RootSymbol, snapshot.LastProviderEventUtc,
                snapshot.LastProviderReceiveUtc, snapshot.LastGatewaySendUtc, snapshot.LastLocalReceiveUtc, snapshot.LastFinalizedBarUtc,
                Age(snapshot.LastProviderEventUtc), Age(snapshot.LastProviderReceiveUtc), Age(snapshot.LastFinalizedBarUtc),
                snapshot.ConnectionState, snapshot.FreshnessStatus,
                snapshot.FreshnessStatus == LiveMarketFreshnessStatus.Live, snapshot.FreshnessReason);
            return new LiveInstrumentStatus(snapshot.RootSymbol, snapshot.ContractSymbol,
                snapshot.ProviderInstrumentId, freshness, snapshot.LastFinalizedBarUtc,
                cursor?.LastTsEvent, cursor?.RecordsSeenAtLastTsEvent ?? 0, cursor?.LastSequence,
                new(0, snapshot.EventToLocalP50Ms, snapshot.EventToLocalP95Ms,
                    snapshot.EventToLocalP99Ms, null),
                new(0, snapshot.GatewayToLocalP50Ms, snapshot.GatewayToLocalP95Ms,
                    snapshot.GatewayToLocalP99Ms, null), snapshot.IsSmtReady,
                ParseWarnings(snapshot.WarningsJson));
        }).ToArray();
        var connectionState = settings.Enabled
            ? session?.State ?? LiveConnectionState.Stopped : LiveConnectionState.Disabled;
        return new(settings.Enabled, settings.Provider, settings.Dataset,
            await store.GetLeaseOwnerAsync(LeaseName, clock.UtcNow, cancellationToken),
            connectionState,
            connectionState == LiveConnectionState.Recovering ? LiveRecoveryMode.IntradayReplay : LiveRecoveryMode.None,
            session is null ? null : MapSession(session), instruments,
            new(snapshots.Sum(value => value.RecordsPerSecond), 0, 0, 0, 0,
                snapshots.Sum(value => value.ChannelDepth), null),
            await store.CountUnresolvedGapsAsync(cancellationToken), null,
            sessions.Select(MapSession).ToArray());
    }

    public async Task<IReadOnlyList<MarketBarDto>> GetRecentBarsAsync(string symbol,
        MarketTimeframe timeframe, int count, CancellationToken cancellationToken)
    {
        if (timeframe is not (MarketTimeframe.OneMinute or MarketTimeframe.TwoMinutes
            or MarketTimeframe.FiveMinutes or MarketTimeframe.FifteenMinutes))
            throw new LiveMarketDataException("LIVE_TIMEFRAME_UNSUPPORTED",
                "Live bars support 1m, 2m, 5m, and 15m timeframes.", false);
        var take = Math.Clamp(count, 1, 2_000);
        var to = clock.UtcNow.AddMinutes(1);
        var from = to.AddSeconds(-(long)(int)timeframe * take * 4L);
        var result = await bars.GetBarsAsync(new(symbol, from, to, timeframe,
            FuturesRollRule.Volume, take, CandleAlignmentProfile.NewYorkAnalytical), cancellationToken);
        return result.TakeLast(take).ToArray();
    }

    public IReadOnlyList<LivePartialBar> GetPartialBars(string? symbol = null) => candleBuilder
        .GetPartialBars().Where(value => string.IsNullOrWhiteSpace(symbol)
            || value.RootSymbol.Equals(symbol, StringComparison.OrdinalIgnoreCase)
            || value.ContractSymbol.Equals(symbol, StringComparison.OrdinalIgnoreCase)).ToArray();

    public Task<LiveIctContextModel> GetIctContextAsync(CancellationToken cancellationToken) =>
        incrementalIct.UpdateAsync(clock.UtcNow, cancellationToken);

    public async Task<IReadOnlyList<IctDetectedScenario>> GetIctScenariosAsync(
        LiveIctScenarioQuery query, CancellationToken cancellationToken)
    {
        var context = await incrementalIct.UpdateAsync(clock.UtcNow, cancellationToken);
        return context.Instruments.SelectMany(value => value.Scenarios)
            .Where(value => string.IsNullOrWhiteSpace(query.Symbol)
                || value.RootSymbol.Equals(query.Symbol, StringComparison.OrdinalIgnoreCase))
            .Where(value => query.State is null || value.State == query.State)
            .Where(value => query.MinimumScore is null || value.Score >= query.MinimumScore)
            .OrderByDescending(value => value.EvaluatedAtUtc).ToArray();
    }

    private decimal? Age(DateTimeOffset? value) => value is null
        ? null : Math.Max(0m, (decimal)(clock.UtcNow - value.Value).TotalMilliseconds);

    private static LiveConnectionSessionModel MapSession(Domain.Entities.LiveMarketDataSession value) =>
        new(value.Id, value.ProviderSessionId, value.State, value.StartedAt, value.AuthenticatedAt,
            value.LiveAt, value.LastRecordReceivedAt, value.LastHeartbeatReceivedAt, value.EndedAt,
            value.ReconnectCount, value.RecoveryCount, value.RecordsReceived, value.RecordsAccepted,
            value.RecordsDeduplicated, value.RecordsRejected, value.ErrorCode, value.SafeFailureReason);

    private static string[] ParseWarnings(string json)
    {
        try { return System.Text.Json.JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (System.Text.Json.JsonException) { return ["LIVE_DIAGNOSTIC_WARNING_INVALID"]; }
    }
}
