using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Abstractions;

public interface ILiveMarketDataStore
{
    Task<bool> TryAcquireLeaseAsync(string leaseName, string ownerInstanceId,
        DateTimeOffset now, TimeSpan duration, CancellationToken cancellationToken);
    Task<bool> RenewLeaseAsync(string leaseName, string ownerInstanceId,
        DateTimeOffset now, TimeSpan duration, CancellationToken cancellationToken);
    Task ReleaseLeaseAsync(string leaseName, string ownerInstanceId,
        CancellationToken cancellationToken);
    Task<string?> GetLeaseOwnerAsync(string leaseName, DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<LiveReplayCursor>> ListCursorsAsync(string provider, string dataset,
        string schema, CancellationToken cancellationToken);
    Task UpsertCursorAsync(string provider, string dataset, string schema,
        LiveReplayCursor cursor, DateTimeOffset now, CancellationToken cancellationToken);

    Task<Guid> StartSessionAsync(string provider, string dataset, DateTimeOffset now,
        CancellationToken cancellationToken);
    Task UpdateSessionStateAsync(Guid sessionId, LiveConnectionState state, DateTimeOffset now,
        string? providerSessionId, CancellationToken cancellationToken);
    Task RecordSessionMessageAsync(Guid sessionId, long received, bool heartbeat, long accepted,
        long deduplicated, long rejected, DateTimeOffset now, CancellationToken cancellationToken);
    Task EndSessionAsync(Guid sessionId, string? errorCode, string? safeReason,
        DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<LiveMarketDataSession>> ListRecentSessionsAsync(int count,
        CancellationToken cancellationToken);

    Task<Guid> StartIngestionRunAsync(string provider, DateTimeOffset now,
        CancellationToken cancellationToken);
    Task CompleteIngestionRunAsync(Guid ingestionRunId, Guid sessionId, string? errorCode,
        string? safeReason, DateTimeOffset now, CancellationToken cancellationToken);
    Task<LiveResolvedInstrument?> ResolveInstrumentAsync(string provider, uint instrumentId,
        string? rawSymbol, string? inputSymbol, DateTimeOffset effectiveFrom,
        CancellationToken cancellationToken);
    Task<LiveBarPersistenceResult> PersistBarAsync(Guid ingestionRunId, string dataset,
        LiveBuiltBar bar, DateTimeOffset now, CancellationToken cancellationToken);

    Task AddDiagnosticSnapshotsAsync(IReadOnlyCollection<LiveMarketDataDiagnosticSnapshot> snapshots,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<LiveMarketDataDiagnosticSnapshot>> ListLatestDiagnosticSnapshotsAsync(
        CancellationToken cancellationToken);
    Task<int> CountUnresolvedGapsAsync(CancellationToken cancellationToken);
}

public sealed record LiveResolvedInstrument(
    Guid FuturesProductId, Guid FuturesContractId, string RootSymbol,
    string ContractSymbol, decimal TickSize, uint ProviderInstrumentId);

public enum LiveBarPersistenceOutcome { Inserted, Duplicate, Revised }

public sealed record LiveBarPersistenceResult(
    LiveBarPersistenceOutcome Outcome, Guid MarketBarId);
