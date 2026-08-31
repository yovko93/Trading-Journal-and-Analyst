using System.Text.Json;
using System.Threading.Channels;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Entities;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Application.Services;

public sealed partial class LiveMarketDataPipeline(
    ILiveRawMarketDataClient client,
    ILiveMarketDataStore store,
    ILiveRecoveryCoordinator recovery,
    ILiveCrossMarketCoordinator coordinator,
    ILiveCandleBuilder candleBuilder,
    IIctIncrementalAnalysisEngine incrementalIct,
    LiveMarketFreshnessCalculator freshnessCalculator,
    IClock clock,
    IctEngineConfiguration ictSettings,
    LiveMarketDataRuntimeSettings settings,
    ILogger<LiveMarketDataPipeline> logger) : ILiveMarketDataPipeline
{
    private const string LeaseName = "databento-live-nq-es-ym";

    private sealed class RootState(int latencyCapacity)
    {
        public string? ContractSymbol { get; set; }
        public uint? InstrumentId { get; set; }
        public DateTimeOffset? LastProviderEvent { get; set; }
        public DateTimeOffset? LastProviderReceive { get; set; }
        public DateTimeOffset? LastGatewaySend { get; set; }
        public DateTimeOffset? LastLocalReceive { get; set; }
        public DateTimeOffset? LastFinalizedBar { get; set; }
        public RollingLatencyMetrics EventToLocal { get; } = new(latencyCapacity);
        public RollingLatencyMetrics GatewayToLocal { get; } = new(latencyCapacity);
        public long Records { get; set; }
    }

    private sealed record BufferedUnknown(LiveGatewayTradeEvent Value, DateTimeOffset BufferedAt);

    public async Task RunAsync(string workerInstanceId, CancellationToken cancellationToken)
    {
        if (!settings.Enabled) return;
        if (!await store.TryAcquireLeaseAsync(LeaseName, workerInstanceId, clock.UtcNow,
                settings.LeaseDuration, cancellationToken))
        {
            await Task.Delay(settings.StandbyPollInterval, cancellationToken);
            return;
        }

        var sessionId = await store.StartSessionAsync(settings.Provider, settings.Dataset,
            clock.UtcNow, cancellationToken);
        var ingestionRunId = await store.StartIngestionRunAsync(settings.Provider,
            clock.UtcNow, cancellationToken);
        string? terminalCode = null;
        string? terminalReason = null;
        try
        {
            var persistedCursors = await store.ListCursorsAsync(settings.Provider,
                settings.Dataset, settings.Schema, cancellationToken);
            var decision = recovery.Decide(persistedCursors, clock.UtcNow);
            if (decision.Mode == LiveRecoveryMode.HistoricalBackfill)
            {
                await store.UpdateSessionStateAsync(sessionId, LiveConnectionState.Recovering,
                    clock.UtcNow, null, cancellationToken);
                await recovery.RecoverHistoricallyAsync(persistedCursors, clock.UtcNow,
                    cancellationToken);
                decision = new(LiveRecoveryMode.None, null, "HISTORICAL_RECOVERY_COMPLETED");
            }

            var attempts = 0;
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await store.UpdateSessionStateAsync(sessionId,
                        attempts == 0 ? LiveConnectionState.Authenticating : LiveConnectionState.Reconnecting,
                        clock.UtcNow, null, cancellationToken);
                    await StreamConnectionAsync(sessionId, ingestionRunId, workerInstanceId,
                        persistedCursors, decision, cancellationToken);
                    if (!cancellationToken.IsCancellationRequested)
                        throw new LiveMarketDataException("LIVE_GATEWAY_CLOSED",
                            "The live gateway closed the stream.", true);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
                catch (LiveMarketDataException exception) when (exception.ErrorCode == "LIVE_REPLAY_AGED_OUT")
                {
                    await recovery.RecoverHistoricallyAsync(persistedCursors, clock.UtcNow,
                        cancellationToken);
                    decision = new(LiveRecoveryMode.None, null, "AGED_OUT_REPLAY_BRIDGED_HISTORICALLY");
                    attempts++;
                }
                catch (LiveMarketDataException exception) when (exception.Reconnectable
                    && settings.ReconnectEnabled && attempts < settings.MaximumConsecutiveReconnectAttempts)
                {
                    attempts++;
                    LogReconnect(logger, exception.ErrorCode, attempts);
                }
                catch (Exception exception) when (exception is not LiveMarketDataException)
                {
                    throw new LiveMarketDataException("LIVE_PIPELINE_FAILED",
                        "The live market-data pipeline stopped safely.", false, exception);
                }

                if (attempts > settings.MaximumConsecutiveReconnectAttempts)
                    throw new LiveMarketDataException("LIVE_RECONNECT_EXHAUSTED",
                        "The live gateway reconnect limit was exhausted.", false);
                var delayMs = Math.Min(settings.MaximumReconnectDelay.TotalMilliseconds,
                    settings.InitialReconnectDelay.TotalMilliseconds * Math.Pow(2, Math.Max(0, attempts - 1)));
                var jitteredDelayMs = delayMs * (0.9d + Random.Shared.NextDouble() * 0.2d);
                await Task.Delay(TimeSpan.FromMilliseconds(jitteredDelayMs), cancellationToken);
                persistedCursors = await store.ListCursorsAsync(settings.Provider,
                    settings.Dataset, settings.Schema, cancellationToken);
                decision = recovery.Decide(persistedCursors, clock.UtcNow);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (LiveMarketDataException exception)
        {
            terminalCode = exception.ErrorCode;
            terminalReason = exception.Message;
            LogStoppedSafely(logger, exception.ErrorCode);
        }
        finally
        {
            try
            {
                await store.EndSessionAsync(sessionId, terminalCode, terminalReason,
                    clock.UtcNow, CancellationToken.None);
                await store.CompleteIngestionRunAsync(ingestionRunId, sessionId, terminalCode,
                    terminalReason, clock.UtcNow, CancellationToken.None);
            }
            finally
            {
                await store.ReleaseLeaseAsync(LeaseName, workerInstanceId, CancellationToken.None);
            }
        }
    }

    private async Task StreamConnectionAsync(Guid sessionId, Guid ingestionRunId,
        string workerInstanceId, IReadOnlyList<LiveReplayCursor> persistedCursors,
        LiveMarketDataRecoveryDecision recoveryDecision, CancellationToken cancellationToken)
    {
        var subscription = new LiveMarketSubscription(settings.ParentSymbols, settings.Dataset,
            settings.Schema, "parent", recoveryDecision.ReplayStart, settings.TsOutEnabled);
        await using var connection = await client.ConnectAsync(subscription, cancellationToken);
        await store.UpdateSessionStateAsync(sessionId, LiveConnectionState.Subscribing,
            clock.UtcNow, connection.Info.ProviderSessionId, cancellationToken);
        var connectionState = recoveryDecision.Mode == LiveRecoveryMode.IntradayReplay
            ? LiveConnectionState.Recovering : LiveConnectionState.Live;
        await store.UpdateSessionStateAsync(sessionId, connectionState, clock.UtcNow,
            connection.Info.ProviderSessionId, cancellationToken);

        var mapping = new Dictionary<uint, LiveResolvedInstrument>();
        foreach (var cursor in persistedCursors)
        {
            var resolved = await store.ResolveInstrumentAsync(settings.Provider,
                cursor.ProviderInstrumentId, null, null, cursor.LastTsEvent.ToDateTimeOffset(), cancellationToken);
            if (resolved is not null) mapping[cursor.ProviderInstrumentId] = resolved;
        }
        var unknown = new List<BufferedUnknown>();
        LiveReplayDeduplicator? deduplicator = recoveryDecision.Mode == LiveRecoveryMode.IntradayReplay
            ? new(persistedCursors) : null;
        var roots = new Dictionary<string, RootState>(StringComparer.OrdinalIgnoreCase)
        {
            ["NQ"] = new(settings.LatencyWindowSize), ["ES"] = new(settings.LatencyWindowSize),
            ["YM"] = new(settings.LatencyWindowSize),
        };
        var observedAtTimestamp = new Dictionary<(uint Instrument, long Timestamp), int>();
        var received = 0L; var accepted = 0L; var duplicates = 0L; var rejected = 0L;
        var lastDiagnostics = clock.UtcNow; var diagnosticStart = lastDiagnostics;
        var heartbeatSeen = false;
        var channelDepth = 0;
        var channel = Channel.CreateBounded<LiveGatewayEvent>(new BoundedChannelOptions(settings.ChannelCapacity)
        {
            SingleReader = true, SingleWriter = true, FullMode = BoundedChannelFullMode.Wait,
        });
        using var connectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var producer = ProduceAsync(connection, channel.Writer, () => Interlocked.Increment(ref channelDepth),
            connectionLifetime.Token);
        var lease = RenewLeaseAsync(workerInstanceId, connectionLifetime);
        using var liveness = CancellationTokenSource.CreateLinkedTokenSource(connectionLifetime.Token);
        liveness.CancelAfter(settings.HeartbeatInterval * settings.HeartbeatTimeoutMultiplier);
        try
        {
            await foreach (var gatewayEvent in channel.Reader.ReadAllAsync(liveness.Token))
            {
                Interlocked.Decrement(ref channelDepth);
                liveness.CancelAfter(settings.HeartbeatInterval * settings.HeartbeatTimeoutMultiplier);
                received++;
                switch (gatewayEvent)
                {
                    case LiveGatewaySymbolMappingEvent symbol:
                    {
                        var resolved = await store.ResolveInstrumentAsync(settings.Provider,
                            symbol.InstrumentId, symbol.RawSymbol, symbol.InputSymbol,
                            symbol.Start.ToDateTimeOffset(), cancellationToken);
                        if (resolved is null) { rejected++; break; }
                        mapping[symbol.InstrumentId] = resolved;
                        foreach (var buffered in unknown.Where(value =>
                                     value.Value.InstrumentId == symbol.InstrumentId).ToArray())
                        {
                            unknown.Remove(buffered);
                            var counts = await ProcessTradeAsync(buffered.Value, resolved, ingestionRunId,
                                deduplicator, observedAtTimestamp, roots, cancellationToken);
                            accepted += counts.Accepted; duplicates += counts.Duplicates; rejected += counts.Rejected;
                        }
                        break;
                    }
                    case LiveGatewayTradeEvent trade:
                    {
                        if (!mapping.TryGetValue(trade.InstrumentId, out var resolved))
                        {
                            if (unknown.Count >= settings.MaximumUnknownInstrumentRecords)
                                throw new LiveMarketDataException("LIVE_UNKNOWN_INSTRUMENT_BUFFER_FULL",
                                    "The unknown-instrument buffer reached its configured capacity.", true);
                            unknown.Add(new(trade, clock.UtcNow));
                            break;
                        }
                        var counts = await ProcessTradeAsync(trade, resolved, ingestionRunId,
                            deduplicator, observedAtTimestamp, roots, cancellationToken);
                        accepted += counts.Accepted; duplicates += counts.Duplicates; rejected += counts.Rejected;
                        break;
                    }
                    case LiveGatewaySystemEvent system:
                        if (system.Code == LiveGatewaySystemCode.Heartbeat) heartbeatSeen = true;
                        if (system.Code == LiveGatewaySystemCode.ReplayCompleted)
                        {
                            deduplicator = null;
                            connectionState = LiveConnectionState.Live;
                            await store.UpdateSessionStateAsync(sessionId, connectionState,
                                clock.UtcNow, connection.Info.ProviderSessionId, cancellationToken);
                        }
                        break;
                    case LiveGatewayErrorEvent error:
                        throw error.Code == LiveGatewayErrorCode.ReplayDataAgedOut
                            ? new LiveMarketDataException("LIVE_REPLAY_AGED_OUT", error.SafeMessage, true)
                            : new LiveMarketDataException($"LIVE_GATEWAY_{error.Code.ToString().ToUpperInvariant()}",
                                error.SafeMessage, !error.IsPermanent);
                }

                var expired = unknown.Where(value => clock.UtcNow - value.BufferedAt
                    > settings.UnknownInstrumentTimeout).ToArray();
                foreach (var value in expired) unknown.Remove(value);
                rejected += expired.Length;
                if (clock.UtcNow - lastDiagnostics >= settings.DiagnosticFlushInterval)
                {
                    await store.RecordSessionMessageAsync(sessionId, received, heartbeatSeen,
                        accepted, duplicates, rejected, clock.UtcNow, cancellationToken);
                    await WriteDiagnosticsAsync(sessionId, connectionState, roots,
                        diagnosticStart, channelDepth, cancellationToken);
                    received = accepted = duplicates = rejected = 0;
                    heartbeatSeen = false;
                    lastDiagnostics = diagnosticStart = clock.UtcNow;
                }
            }
            await producer;
        }
        catch (Exception exception) when (exception is IOException or SocketException)
        {
            throw new LiveMarketDataException("LIVE_TRANSPORT_INTERRUPTED",
                "The live market-data transport was interrupted.", true, exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            if (lease.IsCompletedSuccessfully && !lease.Result)
                throw new LiveMarketDataException("LIVE_LEADER_LEASE_LOST",
                    "The live market-data leader lease was lost.", false, exception);
            throw new LiveMarketDataException("LIVE_HEARTBEAT_TIMEOUT",
                "The Databento live heartbeat timed out.", true, exception);
        }
        finally
        {
            connectionLifetime.Cancel();
            foreach (var trade in coordinator.Flush())
                await PersistCandleResultAsync(candleBuilder.Process(trade), ingestionRunId,
                    observedAtTimestamp, cancellationToken);
            if (received > 0 || accepted > 0 || duplicates > 0 || rejected > 0)
                await store.RecordSessionMessageAsync(sessionId, received, heartbeatSeen,
                    accepted, duplicates, rejected, clock.UtcNow, CancellationToken.None);
            try { await producer; } catch (OperationCanceledException) { }
            try { await lease; } catch (OperationCanceledException) { }
        }
    }

    private async Task<(long Accepted, long Duplicates, long Rejected)> ProcessTradeAsync(
        LiveGatewayTradeEvent gateway, LiveResolvedInstrument instrument, Guid ingestionRunId,
        LiveReplayDeduplicator? deduplicator,
        Dictionary<(uint Instrument, long Timestamp), int> observedAtTimestamp,
        Dictionary<string, RootState> roots, CancellationToken cancellationToken)
    {
        var decision = deduplicator?.Evaluate(gateway.InstrumentId, gateway.TsEvent)
            ?? LiveReplayRecordDecision.Accept;
        if (decision != LiveReplayRecordDecision.Accept) return (0, 1, 0);
        var key = (gateway.InstrumentId, gateway.TsEvent.Value);
        observedAtTimestamp[key] = observedAtTimestamp.GetValueOrDefault(key) + 1;
        var trade = new LiveTradeEvent
        {
            Provider = settings.Provider, RootSymbol = instrument.RootSymbol,
            ContractSymbol = instrument.ContractSymbol, InstrumentId = gateway.InstrumentId,
            PublisherId = gateway.PublisherId, TsEvent = gateway.TsEvent, TsRecv = gateway.TsRecv,
            TsOut = gateway.TsOut, LocalReceivedAt = gateway.LocalReceivedAt,
            Price = gateway.Price, Size = gateway.Size, Sequence = gateway.Sequence,
            AggressorSide = gateway.AggressorSide,
        };
        var state = roots[instrument.RootSymbol];
        if (state.ContractSymbol is not null
            && !state.ContractSymbol.Equals(instrument.ContractSymbol, StringComparison.OrdinalIgnoreCase))
        {
            var rolled = candleBuilder.HandleContractRoll(instrument.RootSymbol,
                state.ContractSymbol, gateway.TsEvent);
            await PersistCandleResultAsync(new(rolled, null), ingestionRunId,
                observedAtTimestamp, cancellationToken);
        }
        state.ContractSymbol = instrument.ContractSymbol; state.InstrumentId = instrument.ProviderInstrumentId;
        state.LastProviderEvent = gateway.TsEvent.ToDateTimeOffset();
        state.LastProviderReceive = gateway.TsRecv.ToDateTimeOffset();
        state.LastGatewaySend = gateway.TsOut?.ToDateTimeOffset();
        state.LastLocalReceive = gateway.LocalReceivedAt; state.Records++;
        state.EventToLocal.TryAdd((decimal)(gateway.LocalReceivedAt - state.LastProviderEvent.Value).TotalMilliseconds);
        if (state.LastGatewaySend is not null)
            state.GatewayToLocal.TryAdd((decimal)(gateway.LocalReceivedAt - state.LastGatewaySend.Value).TotalMilliseconds);
        var rejected = 0L;
        foreach (var ordered in coordinator.Add(trade))
        {
            var result = candleBuilder.Process(ordered);
            if (result.RejectionCode is not null) rejected++;
            if (result.RequiresHistoricalReconciliation)
                await recovery.RecoverHistoricallyAsync([
                    new(ordered.RootSymbol, ordered.InstrumentId, ordered.TsEvent, 1, ordered.Sequence)
                ], clock.UtcNow, cancellationToken);
            await PersistCandleResultAsync(result, ingestionRunId, observedAtTimestamp, cancellationToken);
            foreach (var finalized in result.Finalized)
                roots[finalized.RootSymbol].LastFinalizedBar = finalized.CloseTimeUtc;
        }
        return (1, 0, rejected);
    }

    private async Task PersistCandleResultAsync(LiveCandleProcessResult result, Guid ingestionRunId,
        Dictionary<(uint Instrument, long Timestamp), int> observedAtTimestamp,
        CancellationToken cancellationToken)
    {
        if (result.Finalized.Count == 0) return;
        var latest = DateTimeOffset.MinValue;
        foreach (var bar in result.Finalized)
        {
            await store.PersistBarAsync(ingestionRunId, settings.Dataset, bar, clock.UtcNow,
                cancellationToken);
            latest = bar.CloseTimeUtc > latest ? bar.CloseTimeUtc : latest;
            if (!bar.IsCorrection)
            {
                var count = observedAtTimestamp.GetValueOrDefault(
                    (bar.ProviderInstrumentId, bar.LastTradeTsEvent.Value), 1);
                await store.UpsertCursorAsync(settings.Provider, settings.Dataset, settings.Schema,
                    new(bar.RootSymbol, bar.ProviderInstrumentId, bar.LastTradeTsEvent,
                        count, bar.LastTradeSequence), clock.UtcNow, cancellationToken);
            }
        }
        await incrementalIct.UpdateAsync(latest, cancellationToken);
    }

    private async Task WriteDiagnosticsAsync(Guid sessionId, LiveConnectionState connectionState,
        IReadOnlyDictionary<string, RootState> roots, DateTimeOffset from,
        int channelDepth, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var freshness = roots.ToDictionary(pair => pair.Key, pair => freshnessCalculator.Calculate(pair.Key,
            connectionState, pair.Value.LastProviderEvent, pair.Value.LastProviderReceive,
            pair.Value.LastGatewaySend, pair.Value.LastLocalReceive, pair.Value.LastFinalizedBar),
            StringComparer.OrdinalIgnoreCase);
        var liveTimes = roots.Values.Where(value => value.LastProviderEvent is not null)
            .Select(value => value.LastProviderEvent!.Value).ToArray();
        var smtReady = liveTimes.Length == 3 && freshness.Values.All(value => value.IsFresh)
            && liveTimes.Max() - liveTimes.Min() <= TimeSpan.FromMinutes(ictSettings.SmtTimeToleranceMinutes);
        var elapsed = Math.Max(0.001m, (decimal)(now - from).TotalSeconds);
        var snapshots = roots.Select(pair =>
        {
            var eventLatency = pair.Value.EventToLocal.Snapshot();
            var gatewayLatency = pair.Value.GatewayToLocal.Snapshot();
            var warnings = smtReady ? Array.Empty<string>() : ["SMT_COMPARISON_INCOMPLETE"];
            return new LiveMarketDataDiagnosticSnapshot(sessionId, pair.Key,
                pair.Value.ContractSymbol, pair.Value.InstrumentId, connectionState,
                freshness[pair.Key].Status, freshness[pair.Key].FreshnessReason,
                pair.Value.LastProviderEvent, pair.Value.LastProviderReceive,
                pair.Value.LastGatewaySend, pair.Value.LastLocalReceive,
                pair.Value.LastFinalizedBar, eventLatency.P50Ms, eventLatency.P95Ms,
                eventLatency.P99Ms, gatewayLatency.P50Ms, gatewayLatency.P95Ms,
                gatewayLatency.P99Ms, pair.Value.Records / elapsed, channelDepth,
                smtReady, JsonSerializer.Serialize(warnings), now);
        }).ToArray();
        await store.AddDiagnosticSnapshotsAsync(snapshots, cancellationToken);
        foreach (var state in roots.Values) state.Records = 0;
    }

    private async Task<bool> RenewLeaseAsync(string workerInstanceId,
        CancellationTokenSource lifetime)
    {
        try
        {
            using var timer = new PeriodicTimer(settings.LeaseHeartbeatInterval);
            while (await timer.WaitForNextTickAsync(lifetime.Token))
            {
                if (await store.RenewLeaseAsync(LeaseName, workerInstanceId, clock.UtcNow,
                        settings.LeaseDuration, lifetime.Token)) continue;
                lifetime.Cancel();
                return false;
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        return true;
    }

    private static async Task ProduceAsync(ILiveGatewayConnection connection,
        ChannelWriter<LiveGatewayEvent> writer, Action onWrite, CancellationToken cancellationToken)
    {
        Exception? failure = null;
        try
        {
            await foreach (var value in connection.ReadAllAsync(cancellationToken))
            {
                await writer.WriteAsync(value, cancellationToken);
                onWrite();
            }
        }
        catch (Exception exception) { failure = exception; }
        finally { writer.TryComplete(failure); }
    }

    [LoggerMessage(EventId = 1201, Level = LogLevel.Warning,
        Message = "Live market-data reconnect scheduled after {ErrorCode}; attempt {Attempt}.")]
    private static partial void LogReconnect(ILogger logger, string errorCode, int attempt);

    [LoggerMessage(EventId = 1202, Level = LogLevel.Error,
        Message = "Live market-data pipeline stopped safely with {ErrorCode}; credentials and raw provider content were not logged.")]
    private static partial void LogStoppedSafely(ILogger logger, string errorCode);
}
