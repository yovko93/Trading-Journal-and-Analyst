using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Application.Services;

public sealed class MarketCalendar : IMarketCalendar
{
    private const string ZoneId = "America/New_York";
    private readonly IReadOnlyCollection<MarketCalendarOverrideValue> _overrides;
    public MarketCalendar(IReadOnlyCollection<MarketCalendarOverrideValue>? overrides = null) => _overrides = overrides ?? [];

    public bool IsTradingDay(DateOnly tradingDate, string product)
    {
        ValidateProduct(product);
        var item = Find(tradingDate, product);
        if (item?.Type == MarketCalendarOverrideType.Closed) return false;
        return tradingDate.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
    }

    public IReadOnlyCollection<MarketSessionWindow> GetSessions(DateOnly tradingDate, string product)
    {
        if (!IsTradingDay(tradingDate, product)) return [];
        var item = Find(tradingDate, product); var zoneId = item?.TimeZoneId ?? ZoneId;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var openTime = item?.Type is MarketCalendarOverrideType.LateOpen or MarketCalendarOverrideType.Custom
            ? item.OpenLocal ?? new TimeOnly(18, 0) : new TimeOnly(18, 0);
        var closeTime = item?.Type is MarketCalendarOverrideType.EarlyClose or MarketCalendarOverrideType.Custom
            ? item.CloseLocal ?? new TimeOnly(17, 0) : new TimeOnly(17, 0);
        var openDate = tradingDate.AddDays(-1);
        return [new("CME-ETH", Resolve(openDate, openTime, zone), Resolve(tradingDate, closeTime, zone),
            item?.Type == MarketCalendarOverrideType.EarlyClose)];
    }

    private MarketCalendarOverrideValue? Find(DateOnly date, string product) =>
        _overrides.SingleOrDefault(value => value.Date == date && value.Product.Equals(product, StringComparison.OrdinalIgnoreCase));

    internal static DateTimeOffset Resolve(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(date.ToDateTime(time), DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    private static void ValidateProduct(string product)
    {
        if (Domain.Entities.CanonicalFuturesProductCatalog.Find(product) is null)
            throw new DomainValidationException("The market-data product is unsupported.");
    }
}

public sealed class TradingDayResolver : ITradingDayResolver
{
    public TradingDay GetTradingDay(DateTimeOffset timestamp, string product)
    {
        if (Domain.Entities.CanonicalFuturesProductCatalog.Find(product) is null)
            throw new DomainValidationException("The market-data product is unsupported.");
        var utc = timestamp.ToUniversalTime();
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var local = TimeZoneInfo.ConvertTime(utc, zone);
        var localDate = DateOnly.FromDateTime(local.DateTime);
        var maintenance = local.TimeOfDay >= TimeSpan.FromHours(17) && local.TimeOfDay < TimeSpan.FromHours(18);
        var cmeDate = local.TimeOfDay >= TimeSpan.FromHours(18) ? localDate.AddDays(1) : localDate;
        var tradingDay = cmeDate.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !maintenance;
        return new(DateOnly.FromDateTime(utc.UtcDateTime), localDate, cmeDate, maintenance, tradingDay);
    }
}

public sealed class MarketDataGapDetector : IMarketDataGapDetector
{
    public IReadOnlyCollection<MarketDataGapCandidate> Detect(MarketDataGapDetectionRequest request)
    {
        if (request.Timeframe is not (MarketTimeframe.OneSecond or MarketTimeframe.OneMinute))
            throw new DomainValidationException("Gap detection supports base one-second or one-minute bars only.");
        if (request.ToUtc <= request.FromUtc) throw new DomainValidationException("Gap range is invalid.");
        var calendar = new MarketCalendar(request.CalendarOverrides);
        var resolver = new TradingDayResolver();
        var present = request.PresentOpenTimes.Select(value => value.ToUniversalTime()).ToHashSet();
        var step = TimeSpan.FromSeconds((int)request.Timeframe);
        var missing = new List<DateTimeOffset>();
        for (var value = request.FromUtc.ToUniversalTime(); value < request.ToUtc.ToUniversalTime(); value += step)
        {
            var day = resolver.GetTradingDay(value, request.Product);
            if (!day.IsTradingDay || !calendar.IsTradingDay(day.CmeTradingDate, request.Product)) continue;
            var session = calendar.GetSessions(day.CmeTradingDate, request.Product).SingleOrDefault();
            if (session is null || value < session.OpensAtUtc || value >= session.ClosesAtUtc) continue;
            if (!present.Contains(value)) missing.Add(value);
        }
        if (missing.Count == 0) return [];
        var gaps = new List<MarketDataGapCandidate>(); var start = missing[0]; var previous = start; var count = 1;
        foreach (var value in missing.Skip(1))
        {
            if (value == previous + step) { previous = value; count++; continue; }
            gaps.Add(new(request.FuturesContractId, request.Timeframe, start, previous + step, count));
            start = previous = value; count = 1;
        }
        gaps.Add(new(request.FuturesContractId, request.Timeframe, start, previous + step, count));
        return gaps;
    }
}
