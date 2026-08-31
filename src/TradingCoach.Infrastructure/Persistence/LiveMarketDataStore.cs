using Microsoft.EntityFrameworkCore;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Infrastructure.Persistence;

public sealed class LiveMarketDataStore(
    IDbContextFactory<TradingCoachDbContext> contextFactory) : ILiveMarketDataStore
{
    public async Task<bool> TryAcquireLeaseAsync(string leaseName, string ownerInstanceId,
        DateTimeOffset now, TimeSpan duration, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var leaseId = Guid.NewGuid();
        var expires = now.ToUniversalTime().Add(duration);
        var affected = await db.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO live_market_data_leases
                (id, lease_name, owner_instance_id, acquired_at, expires_at, heartbeat_at)
            VALUES ({leaseId}, {leaseName}, {ownerInstanceId}, {now.ToUniversalTime()}, {expires}, {now.ToUniversalTime()})
            ON CONFLICT (lease_name) DO UPDATE SET
                owner_instance_id = EXCLUDED.owner_instance_id,
                acquired_at = EXCLUDED.acquired_at,
                expires_at = EXCLUDED.expires_at,
                heartbeat_at = EXCLUDED.heartbeat_at
            WHERE live_market_data_leases.owner_instance_id IS NULL
               OR live_market_data_leases.expires_at <= {now.ToUniversalTime()}
               OR live_market_data_leases.owner_instance_id = {ownerInstanceId}", cancellationToken);
        return affected == 1;
    }

    public async Task<bool> RenewLeaseAsync(string leaseName, string ownerInstanceId,
        DateTimeOffset now, TimeSpan duration, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var utc = now.ToUniversalTime();
        var affected = await db.LiveMarketDataLeases.Where(value => value.LeaseName == leaseName
                && value.OwnerInstanceId == ownerInstanceId && value.ExpiresAt > utc)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(value => value.HeartbeatAt, utc)
                .SetProperty(value => value.ExpiresAt, utc.Add(duration)), cancellationToken);
        return affected == 1;
    }

    public async Task ReleaseLeaseAsync(string leaseName, string ownerInstanceId,
        CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await db.LiveMarketDataLeases.Where(value => value.LeaseName == leaseName
                && value.OwnerInstanceId == ownerInstanceId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(value => value.OwnerInstanceId, (string?)null)
                .SetProperty(value => value.AcquiredAt, (DateTimeOffset?)null)
                .SetProperty(value => value.ExpiresAt, (DateTimeOffset?)null)
                .SetProperty(value => value.HeartbeatAt, (DateTimeOffset?)null), cancellationToken);
    }

    public async Task<string?> GetLeaseOwnerAsync(string leaseName, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var utc = now.ToUniversalTime();
        return await db.LiveMarketDataLeases.AsNoTracking()
            .Where(value => value.LeaseName == leaseName && value.ExpiresAt > utc)
            .Select(value => value.OwnerInstanceId).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LiveReplayCursor>> ListCursorsAsync(string provider,
        string dataset, string schema, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.LiveMarketDataCursors.AsNoTracking()
            .Where(value => value.Provider == provider && value.Dataset == dataset && value.Schema == schema
                && value.LastTsEventNs > 0)
            .OrderBy(value => value.RootSymbol).ThenBy(value => value.ProviderInstrumentId)
            .Select(value => new LiveReplayCursor(value.RootSymbol, value.ProviderInstrumentId,
                new UnixNanoseconds(value.LastTsEventNs), value.RecordsSeenAtLastTsEvent, value.LastSequence))
            .ToListAsync(cancellationToken);
    }

    public async Task UpsertCursorAsync(string provider, string dataset, string schema,
        LiveReplayCursor cursor, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.LiveMarketDataCursors.SingleOrDefaultAsync(value => value.Provider == provider
            && value.Dataset == dataset && value.Schema == schema
            && value.ProviderInstrumentId == cursor.ProviderInstrumentId, cancellationToken);
        if (entity is null)
        {
            entity = new(provider, dataset, schema, cursor.RootSymbol, cursor.ProviderInstrumentId, now);
            db.LiveMarketDataCursors.Add(entity);
        }
        entity.Advance(cursor.LastTsEvent.Value, cursor.RecordsSeenAtLastTsEvent,
            cursor.LastSequence, now);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> StartSessionAsync(string provider, string dataset, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var session = new LiveMarketDataSession(provider, dataset, now);
        db.LiveMarketDataSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return session.Id;
    }

    public async Task UpdateSessionStateAsync(Guid sessionId, LiveConnectionState state,
        DateTimeOffset now, string? providerSessionId, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var session = await RequiredSession(db, sessionId, cancellationToken);
        session.Transition(state, now, providerSessionId);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordSessionMessageAsync(Guid sessionId, long received, bool heartbeat, long accepted,
        long deduplicated, long rejected, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var session = await RequiredSession(db, sessionId, cancellationToken);
        session.RecordGatewayMessages(received, heartbeat, now);
        session.AddProcessingCounts(accepted, deduplicated, rejected);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task EndSessionAsync(Guid sessionId, string? errorCode, string? safeReason,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var session = await RequiredSession(db, sessionId, cancellationToken);
        if (string.IsNullOrWhiteSpace(errorCode)) session.Stop(now);
        else session.Fail(errorCode, safeReason ?? "The live session stopped safely.", now);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LiveMarketDataSession>> ListRecentSessionsAsync(int count,
        CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.LiveMarketDataSessions.AsNoTracking().OrderByDescending(value => value.StartedAt)
            .Take(Math.Clamp(count, 1, 100)).ToListAsync(cancellationToken);
    }

    public async Task<Guid> StartIngestionRunAsync(string provider, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var run = new MarketDataIngestionRun(provider, MarketDataIngestionType.LiveStream,
            "NQ,ES,YM", null, MarketTimeframe.OneMinute, now, now.AddDays(1), null, now);
        run.Start(now);
        db.MarketDataIngestionRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);
        return run.Id;
    }

    public async Task CompleteIngestionRunAsync(Guid ingestionRunId, Guid sessionId,
        string? errorCode, string? safeReason, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var run = await db.MarketDataIngestionRuns.SingleAsync(value => value.Id == ingestionRunId,
            cancellationToken);
        if (!string.IsNullOrWhiteSpace(errorCode))
        {
            run.Fail(errorCode, safeReason ?? "The live ingestion run stopped safely.", now);
        }
        else
        {
            var session = await db.LiveMarketDataSessions.AsNoTracking()
                .SingleAsync(value => value.Id == sessionId, cancellationToken);
            var cursors = await db.LiveMarketDataCursors.AsNoTracking()
                .Where(value => value.Provider == run.Provider && value.LastTsEventNs > 0)
                .Select(value => value.LastTsEventNs).ToArrayAsync(cancellationToken);
            run.Complete(Count(session.RecordsReceived), Count(session.RecordsAccepted),
                0, Count(session.RecordsDeduplicated), Count(session.RecordsRejected), 0,
                cursors.Length == 0 ? null : new UnixNanoseconds(cursors.Min()).ToDateTimeOffset(),
                cursors.Length == 0 ? null : new UnixNanoseconds(cursors.Max()).ToDateTimeOffset(),
                session.ProviderSessionId, now);
        }
        await db.SaveChangesAsync(cancellationToken);

        static int Count(long value) => (int)Math.Min(int.MaxValue, Math.Max(0L, value));
    }

    public async Task<LiveResolvedInstrument?> ResolveInstrumentAsync(string provider,
        uint instrumentId, string? rawSymbol, string? inputSymbol, DateTimeOffset effectiveFrom,
        CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var contract = await db.FuturesContracts.Include(value => value.FuturesProduct)
            .Include(value => value.ProviderIdentities).SingleOrDefaultAsync(value =>
                value.ProviderIdentities.Any(identity => identity.Provider == provider
                    && identity.ProviderInstrumentId == instrumentId
                    && identity.EffectiveFrom <= effectiveFrom
                    && (identity.EffectiveTo == null || identity.EffectiveTo > effectiveFrom)), cancellationToken);
        if (contract is null && !string.IsNullOrWhiteSpace(rawSymbol))
        {
            var normalized = rawSymbol.Trim().ToUpperInvariant();
            contract = await db.FuturesContracts.Include(value => value.FuturesProduct)
                .Include(value => value.ProviderIdentities).SingleOrDefaultAsync(value =>
                    value.ProviderSymbol == normalized || value.Symbol == normalized, cancellationToken);
            if (contract is not null && !contract.ProviderIdentities.Any(value => value.Provider == provider
                    && value.ProviderInstrumentId == instrumentId && value.EffectiveTo == null))
            {
                db.FuturesContractProviderIdentities.Add(new(contract.Id, provider, normalized,
                    instrumentId, effectiveFrom, effectiveFrom));
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        if (contract is null || !contract.IsOutright || contract.FuturesProduct is null) return null;
        var root = contract.FuturesProduct.RootSymbol;
        if (root is not ("NQ" or "ES" or "YM")) return null;
        if (!string.IsNullOrWhiteSpace(inputSymbol)
            && !inputSymbol.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
        return new(contract.FuturesProductId, contract.Id, root, contract.Symbol,
            contract.FuturesProduct.TickSize, instrumentId);
    }

    public async Task<LiveBarPersistenceResult> PersistBarAsync(Guid ingestionRunId,
        string dataset, LiveBuiltBar bar, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var contract = await db.FuturesContracts.Include(value => value.FuturesProduct)
            .SingleOrDefaultAsync(value => value.Symbol == bar.ContractSymbol, cancellationToken)
            ?? throw new InvalidOperationException("The mapped futures contract is unavailable.");
        if (contract.FuturesProduct?.RootSymbol != bar.RootSymbol)
            throw new InvalidOperationException("The live bar does not match its canonical product.");
        var existing = await db.MarketBars.SingleOrDefaultAsync(value =>
            value.FuturesContractId == contract.Id && value.Timeframe == MarketTimeframe.OneMinute
            && value.OpenTimeUtc == bar.OpenTimeUtc, cancellationToken);
        if (existing is null)
        {
            var entity = new MarketBar(contract.FuturesProductId, contract.Id, MarketTimeframe.OneMinute,
                bar.OpenTimeUtc, bar.CloseTimeUtc, bar.Open, bar.High, bar.Low, bar.Close, bar.Volume,
                "DatabentoLiveTrades", dataset, bar.ProviderInstrumentId, MarketDataQualityStatus.Valid,
                ingestionRunId, bar.LastTradeTsEvent.ToDateTimeOffset(), now);
            db.MarketBars.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
            return new(LiveBarPersistenceOutcome.Inserted, entity.Id);
        }
        if (existing.HasSameValues(bar.CloseTimeUtc, bar.Open, bar.High, bar.Low, bar.Close,
                bar.Volume, MarketDataQualityStatus.Valid))
            return new(LiveBarPersistenceOutcome.Duplicate, existing.Id);
        db.MarketBarRevisions.Add(new(existing, ingestionRunId, now));
        existing.Revise(bar.CloseTimeUtc, bar.Open, bar.High, bar.Low, bar.Close, bar.Volume,
            MarketDataQualityStatus.Valid, ingestionRunId, bar.LastTradeTsEvent.ToDateTimeOffset(), now);
        await db.MarkOverlappingIctAnalysisRunsStaleAsync(existing.OpenTimeUtc, now,
            $"Source market bar {existing.Id:D} was revised by the live trade stream.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new(LiveBarPersistenceOutcome.Revised, existing.Id);
    }

    public async Task AddDiagnosticSnapshotsAsync(
        IReadOnlyCollection<LiveMarketDataDiagnosticSnapshot> snapshots,
        CancellationToken cancellationToken)
    {
        if (snapshots.Count == 0) return;
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.LiveMarketDataDiagnosticSnapshots.AddRange(snapshots);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LiveMarketDataDiagnosticSnapshot>> ListLatestDiagnosticSnapshotsAsync(
        CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var recent = await db.LiveMarketDataDiagnosticSnapshots.AsNoTracking()
            .OrderByDescending(value => value.CapturedAt).Take(300).ToListAsync(cancellationToken);
        return recent.GroupBy(value => value.RootSymbol, StringComparer.OrdinalIgnoreCase)
            .Select(value => value.First()).OrderBy(value => value.RootSymbol, StringComparer.Ordinal).ToArray();
    }

    public async Task<int> CountUnresolvedGapsAsync(CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.MarketDataGaps.CountAsync(value => value.Status == MarketDataGapStatus.Open
            || value.Status == MarketDataGapStatus.Repairing, cancellationToken);
    }

    private static async Task<LiveMarketDataSession> RequiredSession(TradingCoachDbContext db,
        Guid sessionId, CancellationToken cancellationToken) =>
        await db.LiveMarketDataSessions.SingleOrDefaultAsync(value => value.Id == sessionId, cancellationToken)
        ?? throw new InvalidOperationException("The live market-data session was not found.");
}
