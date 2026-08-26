using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

public sealed class MarketBarAggregator : IMarketBarAggregator
{
    public IReadOnlyList<MarketBarValue> Aggregate(IReadOnlyList<MarketBarValue> source,
        MarketTimeframe targetTimeframe, MarketBarAggregationContext context)
    {
        ArgumentNullException.ThrowIfNull(source); ArgumentNullException.ThrowIfNull(context);
        if (source.Count == 0) return [];
        if (!Enum.IsDefined(targetTimeframe)) throw new DomainValidationException("Target timeframe is invalid.");
        var sourceTimeframe = source[0].Timeframe;
        if (source.Any(value => value.Timeframe != sourceTimeframe))
            throw new DomainValidationException("Source bars must have one timeframe.");
        if ((int)targetTimeframe <= (int)sourceTimeframe || (int)targetTimeframe % (int)sourceTimeframe != 0)
            throw new DomainValidationException("Target timeframe must be a larger exact multiple of the source timeframe.");

        var output = new List<MarketBarValue>();
        foreach (var contractGroup in source.GroupBy(value => new
                 { value.FuturesProductId, value.FuturesContractId, value.ContractSymbol }))
        {
            var ordered = contractGroup.OrderBy(value => value.OpenTimeUtc).ToArray();
            for (var index = 0; index < ordered.Length; index++)
            {
                if (index > 0 && ordered[index].OpenTimeUtc == ordered[index - 1].OpenTimeUtc)
                    throw new DomainValidationException("Duplicate source bar timestamps are not allowed.");
                if (index > 0 && ordered[index].OpenTimeUtc < ordered[index - 1].CloseTimeUtc)
                    throw new DomainValidationException("Overlapping source bars are not allowed.");
                if (ordered[index].CloseTimeUtc <= ordered[index].OpenTimeUtc)
                    throw new DomainValidationException("Source bar boundaries are invalid.");
            }

            foreach (var bucket in ordered.GroupBy(value => GetBucket(value.OpenTimeUtc, targetTimeframe, context.Alignment)))
            {
                var bars = bucket.OrderBy(value => value.OpenTimeUtc).ToArray();
                var expected = (int)targetTimeframe / (int)sourceTimeframe;
                var incomplete = context.MarkIncompleteBuckets && bars.Length != expected;
                output.Add(new(contractGroup.Key.FuturesProductId, contractGroup.Key.FuturesContractId,
                    contractGroup.Key.ContractSymbol, targetTimeframe, bucket.Key.Open,
                    bucket.Key.Close, bars[0].Open, bars.Max(value => value.High),
                    bars.Min(value => value.Low), bars[^1].Close, bars.Sum(value => value.Volume),
                    incomplete ? MarketDataQualityStatus.Incomplete : WorstQuality(bars), context.Alignment.Code));
            }
        }
        return output.OrderBy(value => value.OpenTimeUtc).ThenBy(value => value.ContractSymbol, StringComparer.Ordinal).ToArray();
    }

    private static MarketDataQualityStatus WorstQuality(IReadOnlyCollection<MarketBarValue> bars) =>
        bars.Max(value => value.QualityStatus);

    private static (DateTimeOffset Open, DateTimeOffset Close) GetBucket(
        DateTimeOffset timestamp, MarketTimeframe timeframe, CandleAlignmentProfile alignment)
    {
        var seconds = (long)timeframe;
        if (alignment.Kind == CandleAlignmentKind.Utc)
        {
            var unix = timestamp.ToUniversalTime().ToUnixTimeSeconds();
            var start = unix - Mod(unix, seconds);
            return (DateTimeOffset.FromUnixTimeSeconds(start), DateTimeOffset.FromUnixTimeSeconds(start + seconds));
        }

        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById(alignment.TimeZoneId); }
        catch (TimeZoneNotFoundException) { throw new DomainValidationException($"Time zone '{alignment.TimeZoneId}' is invalid."); }
        var local = TimeZoneInfo.ConvertTime(timestamp, zone).DateTime;
        var anchor = local.Date + alignment.AnchorLocal.ToTimeSpan();
        if (local < anchor) anchor = anchor.AddDays(-1);
        var elapsedSeconds = (long)(local - anchor).TotalSeconds;
        var bucketLocal = anchor.AddSeconds(elapsedSeconds - Mod(elapsedSeconds, seconds));
        return (ResolveLocal(bucketLocal, zone), ResolveLocal(bucketLocal.AddSeconds(seconds), zone));
    }

    private static DateTimeOffset ResolveLocal(DateTime local, TimeZoneInfo zone)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    private static long Mod(long value, long divisor) => (value % divisor + divisor) % divisor;
}
