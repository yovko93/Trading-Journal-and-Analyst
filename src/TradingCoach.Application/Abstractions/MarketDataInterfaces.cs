using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Abstractions;

public interface IHistoricalMarketDataProvider
{
    string ProviderName { get; }
    MarketDataProviderCapabilities Capabilities { get; }
    Task<IReadOnlyList<MarketInstrumentDefinition>> GetInstrumentDefinitionsAsync(
        InstrumentDefinitionQuery query, CancellationToken cancellationToken);
    IAsyncEnumerable<MarketBarRecord> GetBarsAsync(
        HistoricalBarsRequest request, CancellationToken cancellationToken);
}

public interface ILiveMarketDataProvider
{
    string ProviderName { get; }
    IAsyncEnumerable<MarketDataEvent> StreamAsync(
        LiveMarketDataSubscription subscription, CancellationToken cancellationToken);
}

public interface ILiveGatewayConnection : IAsyncDisposable
{
    LiveGatewayConnectionInfo Info { get; }
    IAsyncEnumerable<LiveGatewayEvent> ReadAllAsync(CancellationToken cancellationToken);
}

public interface ILiveRawMarketDataClient
{
    string ProviderName { get; }
    Task<ILiveGatewayConnection> ConnectAsync(
        LiveMarketSubscription subscription, CancellationToken cancellationToken);
}

public interface ILiveCandleBuilder
{
    LiveCandleProcessResult Process(LiveTradeEvent trade);
    IReadOnlyList<LiveBuiltBar> AdvanceWatermark(UnixNanoseconds eventWatermark);
    IReadOnlyList<LivePartialBar> GetPartialBars();
    IReadOnlyList<LiveBuiltBar> HandleContractRoll(string rootSymbol,
        string oldContractSymbol, UnixNanoseconds eventWatermark);
}

public interface ILiveCrossMarketCoordinator
{
    IReadOnlyList<LiveTradeEvent> Add(LiveTradeEvent trade);
    IReadOnlyList<LiveTradeEvent> Flush();
    int BufferedCount { get; }
}

public interface ILiveRecoveryCoordinator
{
    LiveMarketDataRecoveryDecision Decide(
        IReadOnlyCollection<LiveReplayCursor> cursors, DateTimeOffset now);
    Task RecoverHistoricallyAsync(IReadOnlyCollection<LiveReplayCursor> cursors,
        DateTimeOffset throughUtc, CancellationToken cancellationToken);
}

public interface ILiveMarketDataPipeline
{
    Task RunAsync(string workerInstanceId, CancellationToken cancellationToken);
}

public interface ILiveMarketDataQueryService
{
    Task<LiveMarketDataStatusModel> GetStatusAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<MarketBarDto>> GetRecentBarsAsync(string symbol,
        MarketTimeframe timeframe, int count, CancellationToken cancellationToken);
    IReadOnlyList<LivePartialBar> GetPartialBars(string? symbol = null);
    Task<LiveIctContextModel> GetIctContextAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<IctDetectedScenario>> GetIctScenariosAsync(
        LiveIctScenarioQuery query, CancellationToken cancellationToken);
}

public interface IIctIncrementalAnalysisEngine
{
    Task<LiveIctContextModel> UpdateAsync(DateTimeOffset asOfUtc,
        CancellationToken cancellationToken);
    LiveIctContextModel? Current { get; }
}

public interface ICmeFuturesSymbolParser
{
    CmeContractSymbol Parse(string symbol, int referenceYear);
}

public interface IMarketBarAggregator
{
    IReadOnlyList<MarketBarValue> Aggregate(IReadOnlyList<MarketBarValue> source,
        MarketTimeframe targetTimeframe, MarketBarAggregationContext context);
}

public interface IMarketBarValidator
{
    MarketBarValidationResult Validate(MarketBarRecord bar, decimal tickSize);
}

public interface ITradingDayResolver
{
    TradingDay GetTradingDay(DateTimeOffset timestamp, string product);
}

public interface IMarketCalendar
{
    bool IsTradingDay(DateOnly tradingDate, string product);
    IReadOnlyCollection<MarketSessionWindow> GetSessions(DateOnly tradingDate, string product);
}

public interface IMarketDataGapDetector
{
    IReadOnlyCollection<MarketDataGapCandidate> Detect(MarketDataGapDetectionRequest request);
}

public interface IMarketInstrumentCatalogService
{
    Task<InstrumentCatalogSyncResult> SynchronizeAsync(
        InstrumentCatalogSyncRequest request, CancellationToken cancellationToken);
}

public interface IMarketDataBackfillService
{
    Task<MarketDataBackfillResult> BackfillAsync(
        MarketDataBackfillRequest request, Guid? requestedByUserId, CancellationToken cancellationToken);
    Task<MarketDataGapRepairResult> RepairGapAsync(
        Guid gapId, Guid? requestedByUserId, CancellationToken cancellationToken);
}

public interface IMarketDataJobService
{
    Task<MarketDataJobModel> QueueBackfillAsync(MarketDataBackfillRequest request, CancellationToken cancellationToken);
    Task<MarketDataJobModel> QueueCatalogSyncAsync(CancellationToken cancellationToken);
    Task<MarketDataJobModel?> QueueGapRepairAsync(Guid gapId, CancellationToken cancellationToken);
    Task<MarketDataJobModel> QueueSyntheticFixtureAsync(CancellationToken cancellationToken);
    Task<MarketDataJobModel?> GetAsync(Guid id, CancellationToken cancellationToken);
}

public interface IMarketDataJobProcessor
{
    Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken);
}

public interface IMarketBarQueryService
{
    Task<IReadOnlyList<MarketBarDto>> GetBarsAsync(MarketBarQuery query, CancellationToken cancellationToken);
}

public interface IMarketReplayService
{
    IAsyncEnumerable<MarketDataEvent> ReplayAsync(MarketReplayRequest request, CancellationToken cancellationToken);
}

public interface IReplayDelay
{
    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}

public interface IMarketDataCatalogQueryService
{
    Task<IReadOnlyList<FuturesProductModel>> GetProductsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<FuturesContractModel>> GetContractsAsync(string rootSymbol,
        DateTimeOffset? expirationFrom, DateTimeOffset? expirationTo, bool activeOnly, CancellationToken cancellationToken);
    Task<ResolvedContractModel?> GetCurrentContractAsync(string rootSymbol, FuturesRollRule rule,
        DateTimeOffset at, CancellationToken cancellationToken);
    Task<IReadOnlyList<MarketDataIngestionModel>> GetIngestionsAsync(int limit, CancellationToken cancellationToken);
    Task<IReadOnlyList<MarketDataGapModel>> GetGapsAsync(MarketDataGapStatus? status, int limit,
        CancellationToken cancellationToken);
    Task<MarketDataDiagnosticsModel> GetDiagnosticsAsync(CancellationToken cancellationToken);
}

public interface ISyntheticMarketDataFixtureService
{
    Task<MarketDataBackfillResult> LoadAsync(Guid? requestedByUserId, CancellationToken cancellationToken);
}
