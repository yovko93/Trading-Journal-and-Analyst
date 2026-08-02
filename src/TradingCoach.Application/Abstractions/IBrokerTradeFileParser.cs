using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Abstractions;

public interface IBrokerTradeFileParser
{
    ImportSource Source { get; }

    Task<BrokerFileParseResult> ParseAsync(
        Stream stream,
        BrokerFileParseOptions options,
        CancellationToken cancellationToken);
}
