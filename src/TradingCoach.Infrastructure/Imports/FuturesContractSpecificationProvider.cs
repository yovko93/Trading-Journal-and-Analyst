using TradingCoach.Application.Abstractions;
using TradingCoach.Domain.Entities;

namespace TradingCoach.Infrastructure.Importing;

public sealed class FuturesContractSpecificationProvider : IFuturesContractSpecificationProvider
{
    private static readonly IReadOnlyDictionary<string, FuturesContractSpecification> Specifications =
        CanonicalFuturesProductCatalog.Products.ToDictionary(value => value.RootSymbol,
            value => new FuturesContractSpecification(value.RootSymbol, value.PointValue),
            StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyDictionary<string, FuturesContractSpecification> MicroSpecifications =
        new Dictionary<string, FuturesContractSpecification>(StringComparer.OrdinalIgnoreCase)
        {
            ["MNQ"] = new("MNQ", 2m), ["MES"] = new("MES", 5m), ["MYM"] = new("MYM", 0.50m),
        };

    public FuturesContractSpecification? GetSpecification(string instrument) =>
        Specifications.GetValueOrDefault(instrument) ?? MicroSpecifications.GetValueOrDefault(instrument);
}
