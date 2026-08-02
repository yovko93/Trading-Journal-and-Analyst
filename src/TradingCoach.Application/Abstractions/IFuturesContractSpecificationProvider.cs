namespace TradingCoach.Application.Abstractions;

public interface IFuturesContractSpecificationProvider
{
    FuturesContractSpecification? GetSpecification(string instrument);
}

public sealed record FuturesContractSpecification(string Instrument, decimal UsdPerPoint);
