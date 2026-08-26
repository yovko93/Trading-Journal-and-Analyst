using System.Runtime.CompilerServices;
using FluentAssertions;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Application.Services;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Tests;

public sealed class IctReplayParityTests
{
    [Fact]
    public async Task ReplayAndBatchProduceTheSameFinalCanonicalFeatures()
    {
        var data = Data(); var pipeline = Pipeline();
        var batch = pipeline.Analyze(data, "NQ", TickSizes(), IctTestData.Config);
        var engine = new IctReplayAnalysisEngine(new Replay(data), new Loader(data), pipeline,
            IctTestData.Config);
        var nq = data["NQ"];

        var replay = await engine.RunAsync(new("NQ", nq[0].OpenTimeUtc, nq[^1].CloseTimeUtc,
            MarketTimeframe.OneMinute, "ict-v1"), default);

        replay.ProcessedBars.Should().Be(nq.Count);
        replay.Result.Features.Select(Canonical).Should().Equal(batch.Features.Select(Canonical));
    }

    [Fact]
    public async Task ReplayRejectsLoadedBarThatWasNeverObserved()
    {
        var data = Data(); var shortened = data.ToDictionary(value => value.Key,
            value => (IReadOnlyList<IctAnalysisBar>)value.Value.SkipLast(1).ToArray());
        var engine = new IctReplayAnalysisEngine(new Replay(shortened), new Loader(data), Pipeline(),
            IctTestData.Config);
        var nq = data["NQ"];
        var action = () => engine.RunAsync(new("NQ", nq[0].OpenTimeUtc, nq[^1].CloseTimeUtc,
            MarketTimeframe.OneMinute, "ict-v1"), default);
        await action.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*bar that was not observed*");
    }

    private static string Canonical(IctDetectedFeature value) =>
        $"{value.Key}|{value.State}|{value.ConfirmedAtUtc:O}|{value.InvalidatedAtUtc:O}";

    private static Dictionary<string, decimal> TickSizes() =>
        new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        { ["NQ"] = .25m, ["ES"] = .25m, ["YM"] = 1m };

    private static Dictionary<string, IReadOnlyList<IctAnalysisBar>> Data()
    {
        var pattern = Enumerable.Range(0, 4).SelectMany(_ => new[]
        {
            (100m, 102m, 99m, 101m), (101m, 104m, 100m, 103m),
            (103m, 106m, 102m, 105m), (105m, 105m, 100m, 101m),
            (101m, 103m, 98m, 99m), (99m, 107m, 98m, 106m),
        }).ToArray();
        var nq = IctTestData.Bars(pattern);
        return new Dictionary<string, IReadOnlyList<IctAnalysisBar>>(StringComparer.OrdinalIgnoreCase)
        {
            ["NQ"] = nq,
            ["ES"] = nq.Select(value => value with { RootSymbol = "ES", ContractSymbol = "ESU6" }).ToArray(),
            ["YM"] = nq.Select(value => value with { RootSymbol = "YM", ContractSymbol = "YMU6" }).ToArray(),
        };
    }

    private static IctDetectionPipeline Pipeline() => new(new SwingDetector(),
        new ReferenceLevelDetector(new TradingDayResolver()), new LiquidityDetector(),
        new LiquiditySweepDetector(), new DisplacementDetector(new WilderAtrCalculator()),
        new FairValueGapDetector(), new StructureDetector(), new CisdDetector(),
        new OrderBlockDetector(), new BreakerDetector(), new DealingRangeDetector(),
        new OteDetector(), new SmtDetector(), new IctScenarioEngine(new IctModelMatcher()),
        new IctScenarioOutcomeEvaluator());

    private sealed class Loader(IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>> values)
        : IIctAnalysisBarLoader
    {
        public Task<IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>>> LoadBarsAsync(
            IctAnalysisRequest request, CancellationToken cancellationToken) => Task.FromResult(values);
    }

    private sealed class Replay(IReadOnlyDictionary<string, IReadOnlyList<IctAnalysisBar>> values)
        : IMarketReplayService
    {
        public async IAsyncEnumerable<MarketDataEvent> ReplayAsync(MarketReplayRequest request,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var bar in values.GetValueOrDefault(request.Symbol, []))
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return new BarClosedMarketDataEvent(new(bar.MarketBarId, bar.RootSymbol,
                    bar.ContractSymbol, bar.Timeframe, bar.OpenTimeUtc, bar.CloseTimeUtc,
                    bar.Open, bar.High, bar.Low, bar.Close, bar.Volume, bar.QualityStatus,
                    "new-york-analytical", bar.IsFirstBarAfterRoll, null));
                await Task.Yield();
            }
        }
    }
}
