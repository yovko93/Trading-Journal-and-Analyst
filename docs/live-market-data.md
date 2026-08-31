# Coordinated live market data

TradingCoach can ingest a single coordinated Databento Raw stream for `NQ.FUT`, `ES.FUT`, and `YM.FUT`. It is disabled by default and terminates at canonical market bars plus deterministic ICT research context. It does not generate alerts, call AI, place orders, or expose an execution API.

## Data flow

```text
Databento Raw TCP / DBN v3 trades + mappings + system/error records
  -> bounded channel and per-instrument event-time reorder
  -> parent-symbol-to-dated-contract resolution
  -> exact trade-based 1m candles
  -> canonical MarketBar insert/revision + durable replay cursor
  -> deterministic 2m/5m/15m/1h aggregation
  -> bounded incremental ICT context for NQ/ES/YM
  -> authenticated API and read-only Blazor monitoring
```

One Worker owns the stream through the PostgreSQL lease `databento-live-nq-es-ym`. Another Worker remains passive and may acquire an expired lease. The bounded channel applies backpressure; unknown mappings and event reordering also have explicit capacity/time limits.

## Configuration

Set configuration through environment variables or a secret store. Do not put a real key in JSON or source control.

```powershell
$env:MarketData__Live__Enabled = "true"
$env:DATABENTO_API_KEY = "<secret>"
$env:MarketData__Live__Databento__Dataset = "GLBX.MDP3"
$env:MarketData__Live__Databento__Host = "glbx-mdp3.lsg.databento.com"
$env:MarketData__Live__Databento__Port = "13000"
```

`MarketData:Live:Databento` controls connection/authentication timeouts, heartbeat behavior, `ts_out`, reconnect backoff, and the 24-hour intraday replay window. `MarketData:Live` controls candle lateness/correction windows, bounded buffers, freshness thresholds, leader lease, diagnostic flush, and ICT lookback. The exact example surface is in `.env.example` and both API/Worker `appsettings.json` files.

The Worker is the only process that connects to the provider. The API and Web app read persisted diagnostics/bars and in-process partial-candle state. With live mode disabled, the rest of TradingCoach behaves normally.

## Authentication and DBN scope

The Raw adapter uses CRAM SHA-256 authentication, requests `encoding=dbn`, subscribes once with `schema=trades`, `stype_in=parent`, and the three parent symbols, and then sends one `start_session=1`. The implementation accepts DBN version 3 and only the records needed by this path: trades, symbol mappings, system messages, and error messages. Unknown record types, unsupported versions, impossible lengths, malformed control messages, and undefined timestamps/prices fail closed with safe error codes.

The credential is read at startup, used only for authentication, and never persisted, returned by an endpoint, or included in logs. Raw provider payloads and authentication responses are not logged.

## Event time, candles, and corrections

`ts_event` is the ordering and candle timestamp. `ts_recv`, optional `ts_out`, and local receive time are retained for diagnostics. Nanosecond values remain integer nanoseconds until a .NET/PostgreSQL boundary; prices use the DBN fixed-price scale and `decimal`, with no floating-point rounding.

The candle builder maintains independent state per dated contract, orders trades deterministically by event nanoseconds/sequence/arrival, and produces exact trade OHLCV. It does not synthesize empty minutes and never mixes a roll across contracts. A bar finalizes only after the event-time watermark passes its close plus allowed lateness. The current partial candle is diagnostic only and is excluded from ICT.

A late trade inside the correction window creates a `MarketBarRevision`, updates the canonical bar, and marks overlapping completed ICT/AI-derived analyses stale. A trade outside that window is rejected from the in-memory candle and invokes the historical backfill bridge for reconciliation.

## Cursors, reconnect, and recovery

The durable cursor key is provider/dataset/schema/provider-instrument. It stores the exact last `ts_event` nanoseconds, the number of accepted records at that nanosecond, and the last sequence. The cursor advances only after the corresponding finalized canonical bar is persisted; it never moves backwards.

Reconnect uses bounded exponential backoff with jitter. If the cursor is within Databento's configured intraday replay window, the next subscription requests replay from the earliest coordinated cursor. Records older than the cursor and already-seen ordinals at its exact nanosecond are discarded, while a new ordinal at the same nanosecond is accepted. A cursor outside the replay window, or a provider aged-out error, runs the existing historical backfill before live streaming resumes.

Graceful shutdown does not force-finalize partial bars. The next session replays from the durable boundary, so unfinalized trades are rebuilt rather than silently promoted.

## Freshness, SMT, and diagnostics

Freshness is based on provider event time and CME trading-day/maintenance awareness, not merely socket traffic. Status distinguishes disabled/disconnected/recovering/market-closed/live/delayed/stale. Diagnostics retain provider-event, provider-receive, gateway-send, local-receive, and last-finalized-bar timestamps, rolling p50/p95/p99 event-to-local and gateway-to-local latency, throughput, channel depth, heartbeat, session, reconnect/recovery counts, cursors, and unresolved gaps.

Cross-market SMT is published only when all three instruments are live and mutually aligned inside the configured tolerance. Missing, stale, or recovering peers produce `SMT_COMPARISON_INCOMPLETE` and suppress live SMT output rather than comparing mismatched horizons.

Authenticated endpoints:

- `GET /api/market-data/live/status`
- `GET /api/market-data/live/bars?symbol=NQ&timeframe=5m&count=300`
- `GET /api/market-data/live/partial-bars?symbol=NQ`
- `GET /api/ict/live/context`
- `GET /api/ict/live/scenarios`

The Blazor pages are **Market Analysis → Live** and **Settings → Live Data**.

## Verification

The ordinary suite uses deterministic DBN fixtures and a local fake Raw TCP gateway; it makes no provider call. It verifies fragmented reads, authentication/request shape, mappings, heartbeat/replay system events, forced disconnect, strict parsing, exact timestamps/prices, candle and replay behavior, PostgreSQL lease failover, cursor monotonicity, revision/staleness, authenticated diagnostics, and historical/replay/raw parity across NQ/ES/YM at 1m/2m/5m/15m/1h.

An optional provider smoke test runs only when both `DATABENTO_LIVE_SMOKE_TEST=true` and `DATABENTO_API_KEY` are present:

```powershell
dotnet test tests/TradingCoach.Application.Tests/TradingCoach.Application.Tests.csproj `
  --filter FullyQualifiedName~DatabentoRawLiveSmokeTests
```

Provider entitlement, exchange licensing, connection limits, and usage cost remain the deployment owner's responsibility. No entitlement or redistribution assumption is encoded in the application.

## Current limitations

The adapter is intentionally limited to Databento Raw DBN v3 trades for NQ/ES/YM parent symbols. It does not ingest MBP/order-book data, synthesize zero-trade bars, publish live alerts, run live AI automatically, execute orders, or provide high-availability coordination beyond one PostgreSQL-backed leader. Incremental ICT recomputes a bounded recent window rather than retaining every detector's internal state indefinitely.
