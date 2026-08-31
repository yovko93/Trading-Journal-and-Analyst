using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class LiveMarketDataCursor
{
    private LiveMarketDataCursor() { }

    public LiveMarketDataCursor(string provider, string dataset, string schema, string rootSymbol,
        uint providerInstrumentId, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        Provider = Guard.Required(provider, nameof(provider));
        Dataset = Guard.Required(dataset, nameof(dataset));
        Schema = Guard.Required(schema, nameof(schema));
        RootSymbol = Guard.Required(rootSymbol, nameof(rootSymbol)).ToUpperInvariant();
        ProviderInstrumentId = providerInstrumentId;
        UpdatedAt = Guard.Utc(now);
    }

    public Guid Id { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string Dataset { get; private set; } = string.Empty;
    public string Schema { get; private set; } = string.Empty;
    public string RootSymbol { get; private set; } = string.Empty;
    public uint ProviderInstrumentId { get; private set; }
    public long LastTsEventNs { get; private set; }
    public int RecordsSeenAtLastTsEvent { get; private set; }
    public uint? LastSequence { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Advance(long timestampNanoseconds, int recordsSeenAtTimestamp,
        uint? sequence, DateTimeOffset now)
    {
        if (timestampNanoseconds < LastTsEventNs)
            throw new DomainValidationException("A live cursor cannot move backwards.");
        if (recordsSeenAtTimestamp < 1)
            throw new DomainValidationException("A live cursor timestamp must contain at least one record.");
        if (timestampNanoseconds == LastTsEventNs
            && recordsSeenAtTimestamp < RecordsSeenAtLastTsEvent)
            throw new DomainValidationException("A live cursor ordinal cannot move backwards.");

        LastTsEventNs = timestampNanoseconds;
        RecordsSeenAtLastTsEvent = recordsSeenAtTimestamp;
        LastSequence = sequence;
        UpdatedAt = Guard.Utc(now);
    }
}

public sealed class LiveMarketDataSession
{
    private LiveMarketDataSession() { }

    public LiveMarketDataSession(string provider, string dataset, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        Provider = Guard.Required(provider, nameof(provider));
        Dataset = Guard.Required(dataset, nameof(dataset));
        State = LiveConnectionState.Connecting;
        StartedAt = CreatedAt = Guard.Utc(now);
    }

    public Guid Id { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string Dataset { get; private set; } = string.Empty;
    public string? ProviderSessionId { get; private set; }
    public LiveConnectionState State { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? AuthenticatedAt { get; private set; }
    public DateTimeOffset? LiveAt { get; private set; }
    public DateTimeOffset? LastRecordReceivedAt { get; private set; }
    public DateTimeOffset? LastHeartbeatReceivedAt { get; private set; }
    public DateTimeOffset? DisconnectedAt { get; private set; }
    public DateTimeOffset? EndedAt { get; private set; }
    public int ReconnectCount { get; private set; }
    public int RecoveryCount { get; private set; }
    public long RecordsReceived { get; private set; }
    public long RecordsAccepted { get; private set; }
    public long RecordsDeduplicated { get; private set; }
    public long RecordsRejected { get; private set; }
    public string? DisconnectReason { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? SafeFailureReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void Transition(LiveConnectionState state, DateTimeOffset now, string? providerSessionId = null)
    {
        State = Guard.Defined(state, nameof(state));
        var utc = Guard.Utc(now);
        if (!string.IsNullOrWhiteSpace(providerSessionId)) ProviderSessionId = providerSessionId.Trim();
        if (state == LiveConnectionState.Subscribing && AuthenticatedAt is null) AuthenticatedAt = utc;
        if (state == LiveConnectionState.Live && LiveAt is null) LiveAt = utc;
        if (state is LiveConnectionState.Reconnecting) ReconnectCount++;
        if (state is LiveConnectionState.Recovering) RecoveryCount++;
    }

    public void RecordGatewayMessages(long received, bool heartbeat, DateTimeOffset now)
    {
        if (received < 0) throw new DomainValidationException("Live received counter cannot be negative.");
        LastRecordReceivedAt = Guard.Utc(now);
        if (heartbeat) LastHeartbeatReceivedAt = LastRecordReceivedAt;
        RecordsReceived += received;
    }

    public void AddProcessingCounts(long accepted, long deduplicated, long rejected)
    {
        if (accepted < 0 || deduplicated < 0 || rejected < 0)
            throw new DomainValidationException("Live processing counters cannot be negative.");
        RecordsAccepted += accepted;
        RecordsDeduplicated += deduplicated;
        RecordsRejected += rejected;
    }

    public void Disconnect(string reason, DateTimeOffset now)
    {
        DisconnectReason = Guard.Optional(reason);
        DisconnectedAt = Guard.Utc(now);
    }

    public void Fail(string code, string reason, DateTimeOffset now)
    {
        ErrorCode = Guard.Required(code, nameof(code));
        SafeFailureReason = Guard.Required(reason, nameof(reason));
        State = LiveConnectionState.Faulted;
        EndedAt = Guard.Utc(now);
    }

    public void Stop(DateTimeOffset now)
    {
        State = LiveConnectionState.Stopped;
        EndedAt = Guard.Utc(now);
    }
}

public sealed class LiveMarketDataLease
{
    private LiveMarketDataLease() { }

    public LiveMarketDataLease(string leaseName)
    {
        Id = Guid.NewGuid();
        LeaseName = Guard.Required(leaseName, nameof(leaseName));
    }

    public Guid Id { get; private set; }
    public string LeaseName { get; private set; } = string.Empty;
    public string? OwnerInstanceId { get; private set; }
    public DateTimeOffset? AcquiredAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset? HeartbeatAt { get; private set; }

    public bool TryAcquire(string ownerInstanceId, DateTimeOffset now, TimeSpan duration)
    {
        var utc = Guard.Utc(now);
        if (duration <= TimeSpan.Zero) throw new DomainValidationException("Lease duration must be positive.");
        if (OwnerInstanceId is not null && ExpiresAt > utc && OwnerInstanceId != ownerInstanceId) return false;
        OwnerInstanceId = Guard.Required(ownerInstanceId, nameof(ownerInstanceId));
        AcquiredAt = utc;
        HeartbeatAt = utc;
        ExpiresAt = utc.Add(duration);
        return true;
    }

    public bool Renew(string ownerInstanceId, DateTimeOffset now, TimeSpan duration)
    {
        var utc = Guard.Utc(now);
        if (OwnerInstanceId != ownerInstanceId || ExpiresAt <= utc || duration <= TimeSpan.Zero) return false;
        HeartbeatAt = utc;
        ExpiresAt = utc.Add(duration);
        return true;
    }

    public void Release(string ownerInstanceId)
    {
        if (OwnerInstanceId != ownerInstanceId) return;
        OwnerInstanceId = null;
        AcquiredAt = null;
        ExpiresAt = null;
        HeartbeatAt = null;
    }
}

public sealed class LiveMarketDataDiagnosticSnapshot
{
    private LiveMarketDataDiagnosticSnapshot() { }

    public LiveMarketDataDiagnosticSnapshot(Guid sessionId, string rootSymbol, string? contractSymbol,
        uint? providerInstrumentId, LiveConnectionState connectionState,
        LiveMarketFreshnessStatus freshnessStatus, string freshnessReason,
        DateTimeOffset? lastProviderEventUtc, DateTimeOffset? lastProviderReceiveUtc,
        DateTimeOffset? lastGatewaySendUtc, DateTimeOffset? lastLocalReceiveUtc,
        DateTimeOffset? lastFinalizedBarUtc, decimal? eventToLocalP50Ms,
        decimal? eventToLocalP95Ms, decimal? eventToLocalP99Ms,
        decimal? gatewayToLocalP50Ms, decimal? gatewayToLocalP95Ms,
        decimal? gatewayToLocalP99Ms, decimal recordsPerSecond, int channelDepth,
        bool isSmtReady, string warningsJson, DateTimeOffset capturedAt)
    {
        Id = Guid.NewGuid();
        SessionId = Guard.NotEmpty(sessionId, nameof(sessionId));
        RootSymbol = Guard.Required(rootSymbol, nameof(rootSymbol)).ToUpperInvariant();
        ContractSymbol = Guard.Optional(contractSymbol)?.ToUpperInvariant();
        ProviderInstrumentId = providerInstrumentId;
        ConnectionState = Guard.Defined(connectionState, nameof(connectionState));
        FreshnessStatus = Guard.Defined(freshnessStatus, nameof(freshnessStatus));
        FreshnessReason = Guard.Required(freshnessReason, nameof(freshnessReason));
        LastProviderEventUtc = lastProviderEventUtc?.ToUniversalTime();
        LastProviderReceiveUtc = lastProviderReceiveUtc?.ToUniversalTime();
        LastGatewaySendUtc = lastGatewaySendUtc?.ToUniversalTime();
        LastLocalReceiveUtc = lastLocalReceiveUtc?.ToUniversalTime();
        LastFinalizedBarUtc = lastFinalizedBarUtc?.ToUniversalTime();
        EventToLocalP50Ms = eventToLocalP50Ms;
        EventToLocalP95Ms = eventToLocalP95Ms;
        EventToLocalP99Ms = eventToLocalP99Ms;
        GatewayToLocalP50Ms = gatewayToLocalP50Ms;
        GatewayToLocalP95Ms = gatewayToLocalP95Ms;
        GatewayToLocalP99Ms = gatewayToLocalP99Ms;
        RecordsPerSecond = recordsPerSecond;
        ChannelDepth = Guard.NonNegative(channelDepth, nameof(channelDepth));
        IsSmtReady = isSmtReady;
        WarningsJson = Guard.Required(warningsJson, nameof(warningsJson));
        CapturedAt = Guard.Utc(capturedAt);
    }

    public Guid Id { get; private set; }
    public Guid SessionId { get; private set; }
    public LiveMarketDataSession? Session { get; private set; }
    public string RootSymbol { get; private set; } = string.Empty;
    public string? ContractSymbol { get; private set; }
    public uint? ProviderInstrumentId { get; private set; }
    public LiveConnectionState ConnectionState { get; private set; }
    public LiveMarketFreshnessStatus FreshnessStatus { get; private set; }
    public string FreshnessReason { get; private set; } = string.Empty;
    public DateTimeOffset? LastProviderEventUtc { get; private set; }
    public DateTimeOffset? LastProviderReceiveUtc { get; private set; }
    public DateTimeOffset? LastGatewaySendUtc { get; private set; }
    public DateTimeOffset? LastLocalReceiveUtc { get; private set; }
    public DateTimeOffset? LastFinalizedBarUtc { get; private set; }
    public decimal? EventToLocalP50Ms { get; private set; }
    public decimal? EventToLocalP95Ms { get; private set; }
    public decimal? EventToLocalP99Ms { get; private set; }
    public decimal? GatewayToLocalP50Ms { get; private set; }
    public decimal? GatewayToLocalP95Ms { get; private set; }
    public decimal? GatewayToLocalP99Ms { get; private set; }
    public decimal RecordsPerSecond { get; private set; }
    public int ChannelDepth { get; private set; }
    public bool IsSmtReady { get; private set; }
    public string WarningsJson { get; private set; } = "[]";
    public DateTimeOffset CapturedAt { get; private set; }
}
