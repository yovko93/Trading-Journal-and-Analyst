using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class IctReplayAnalysisEngine(
    IMarketReplayService replay,
    IIctAnalysisBarLoader barLoader,
    IIctDetectionPipeline pipeline,
    IctEngineConfiguration configuration) : IIctReplayAnalysisEngine
{
    private static readonly string[] Roots = ["NQ", "ES", "YM"];

    public async Task<IctReplayResult> RunAsync(IctReplayAnalysisRequest request,
        CancellationToken cancellationToken)
    {
        configuration.Validate();
        var requestedRoot = MarketInstrumentCatalogService.NormalizeRoot(request.Symbol);
        var state = new Dictionary<(string Root, MarketTimeframe Timeframe, string Session), List<MarketBarDto>>();
        var observedThrough = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        var processed = 0;
        foreach (var root in Roots)
        {
            DateTimeOffset? previous = null;
            await foreach (var marketEvent in replay.ReplayAsync(new(root, request.From,
                               request.To, request.BaseTimeframe, FuturesRollRule.Volume,
                               MarketReplaySpeed.Immediate), cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (marketEvent.TimestampUtc < previous)
                    throw new InvalidOperationException($"{root} market replay events must be chronological.");
                previous = marketEvent.TimestampUtc;
                if (marketEvent is not BarClosedMarketDataEvent closed) continue;
                var session = SessionAt(closed.Bar.CloseTimeUtc) ?? "OutsideAnalyticalSession";
                var key = (root, closed.Bar.Timeframe, session);
                if (!state.TryGetValue(key, out var values)) state[key] = values = [];
                values.Add(closed.Bar);
                observedThrough[root] = closed.Bar.CloseTimeUtc;
                if (root == requestedRoot) processed++;
            }
        }
        var analysisRequest = new IctAnalysisRequest(request.Symbol, request.From, request.To,
            request.BaseTimeframe, request.ConfigurationVersion);
        var bars = await barLoader.LoadBarsAsync(analysisRequest, cancellationToken);
        foreach (var pair in bars)
        foreach (var bar in pair.Value.Where(value => value.Timeframe == request.BaseTimeframe))
            if (!observedThrough.TryGetValue(pair.Key, out var through) || bar.CloseTimeUtc > through)
                throw new InvalidOperationException("Replay analysis attempted to consume a bar that was not observed.");
        var tickSizes = CanonicalFuturesProductCatalog.Products.ToDictionary(value => value.RootSymbol,
            value => value.TickSize, StringComparer.OrdinalIgnoreCase);
        var result = pipeline.Analyze(bars, requestedRoot, tickSizes, configuration);
        return new(result, processed);
    }

    private static string? SessionAt(DateTimeOffset timestamp)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var time = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(timestamp, zone).DateTime);
        return MarketSessionCatalog.Analytical.FirstOrDefault(value => value.CrossesMidnight
            ? time >= value.StartLocal || time < value.EndLocal
            : time >= value.StartLocal && time < value.EndLocal)?.Code;
    }
}
