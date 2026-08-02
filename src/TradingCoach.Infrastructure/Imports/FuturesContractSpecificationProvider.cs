using TradingCoach.Application.Abstractions;

namespace TradingCoach.Infrastructure.Importing;

public sealed class FuturesContractSpecificationProvider : IFuturesContractSpecificationProvider
{
    private static readonly IReadOnlyDictionary<string, FuturesContractSpecification> Specifications =
        new Dictionary<string, FuturesContractSpecification>(StringComparer.OrdinalIgnoreCase)
        {
            ["NQ"] = new("NQ", 20m),
            ["MNQ"] = new("MNQ", 2m),
            ["ES"] = new("ES", 50m),
            ["MES"] = new("MES", 5m),
            ["YM"] = new("YM", 5m),
            ["MYM"] = new("MYM", 0.50m),
        };

    public FuturesContractSpecification? GetSpecification(string instrument) =>
        Specifications.GetValueOrDefault(instrument);
}
