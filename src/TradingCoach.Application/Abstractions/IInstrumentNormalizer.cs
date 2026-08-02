namespace TradingCoach.Application.Abstractions;

public interface IInstrumentNormalizer
{
    InstrumentNormalizationResult Normalize(string symbol, string? contractSymbol = null);
}

public sealed record InstrumentNormalizationResult(string Instrument, string? ContractSymbol);
