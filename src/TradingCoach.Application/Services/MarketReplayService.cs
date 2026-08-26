using System.Runtime.CompilerServices;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class MarketReplayService(IMarketBarQueryService queries, IReplayDelay delay) : IMarketReplayService
{
    public async IAsyncEnumerable<MarketDataEvent> ReplayAsync(MarketReplayRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var bars = await queries.GetBarsAsync(new(request.Symbol, request.From, request.To,
            request.Timeframe, request.RollRule, 100_000), cancellationToken);
        DateTimeOffset? previous = null;
        foreach (var bar in bars.OrderBy(value => value.OpenTimeUtc).ThenBy(value => value.ContractSymbol, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (previous is not null && request.Speed != MarketReplaySpeed.Immediate)
            {
                var elapsed = bar.OpenTimeUtc - previous.Value;
                await delay.DelayAsync(TimeSpan.FromTicks(elapsed.Ticks / (int)request.Speed), cancellationToken);
            }
            if (bar.IsFirstBarAfterRoll && bar.PreviousContractSymbol is not null)
                yield return new ContractRolledMarketDataEvent(bar.OpenTimeUtc, bar.PreviousContractSymbol,
                    bar.ContractSymbol, request.RollRule);
            yield return new BarClosedMarketDataEvent(bar);
            previous = bar.OpenTimeUtc;
        }
    }
}

public sealed class SystemReplayDelay : IReplayDelay
{
    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) => Task.Delay(delay, cancellationToken);
}

public sealed class ReplayLiveMarketDataProvider(IMarketReplayService replay) : ILiveMarketDataProvider
{
    public string ProviderName => "StoredReplay";
    public IAsyncEnumerable<MarketDataEvent> StreamAsync(LiveMarketDataSubscription subscription,
        CancellationToken cancellationToken) => replay.ReplayAsync(new(subscription.Symbol,
            subscription.From ?? DateTimeOffset.MinValue, DateTimeOffset.MaxValue,
            subscription.Timeframe, FuturesRollRule.Volume, MarketReplaySpeed.Immediate), cancellationToken);
}
