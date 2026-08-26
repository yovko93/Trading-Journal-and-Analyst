using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed class MarketBarValidator : IMarketBarValidator
{
    public MarketBarValidationResult Validate(MarketBarRecord bar, decimal tickSize)
    {
        var errors = new List<string>();
        if (bar.CloseTimeUtc <= bar.OpenTimeUtc) errors.Add("MARKET_DATA_INVALID_TIMESTAMP");
        if (bar.Open <= 0 || bar.High <= 0 || bar.Low <= 0 || bar.Close <= 0) errors.Add("MARKET_DATA_NON_POSITIVE_PRICE");
        if (bar.High < bar.Open || bar.High < bar.Close || bar.High < bar.Low) errors.Add("MARKET_DATA_INVALID_HIGH");
        if (bar.Low > bar.Open || bar.Low > bar.Close) errors.Add("MARKET_DATA_INVALID_LOW");
        if (bar.Volume < 0) errors.Add("MARKET_DATA_NEGATIVE_VOLUME");
        if (tickSize <= 0) errors.Add("MARKET_DATA_INVALID_TICK_SIZE");
        else if (!Aligned(bar.Open, tickSize) || !Aligned(bar.High, tickSize)
                 || !Aligned(bar.Low, tickSize) || !Aligned(bar.Close, tickSize))
            errors.Add("MARKET_DATA_TICK_MISALIGNED");
        return new(errors.Count == 0 ? MarketDataQualityStatus.Valid : MarketDataQualityStatus.Invalid, errors);
    }

    private static bool Aligned(decimal price, decimal tickSize) => price % tickSize == 0m;
}
