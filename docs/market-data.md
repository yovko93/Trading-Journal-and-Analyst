# Market-data foundation

Milestone 7 adds historical market-data infrastructure for the CME E-mini Nasdaq-100 (`NQ`), E-mini S&P 500 (`ES`), and E-mini Dow (`YM`). It is a factual data/replay boundary only: it does not produce directional analysis, trading recommendations, signals, or orders.

## Canonical products and contracts

The three products are seeded as global reference data:

| Root | Tick size | Tick value (USD) | Point value (USD) |
| --- | ---: | ---: | ---: |
| NQ | 0.25 | 5.00 | 20.00 |
| ES | 0.25 | 12.50 | 50.00 |
| YM | 1.00 | 5.00 | 5.00 |

`FuturesProduct` is the stable canonical identity. `FuturesContract` is a dated, tradable instrument with its exact symbol, month code/year, trading/expiration dates, provider symbol and instrument ID. `FuturesContractProviderIdentity` retains effective-dated external identities rather than treating a provider symbol as the domain key.

The CME parser supports every standard month code (`F G H J K M N Q U V X Z`), one/two/four-digit contract years, and the configured E-mini and Micro roots. Ambiguous three-digit years, invalid month codes, malformed text, and unsupported roots are rejected explicitly.

## Roll and continuous-contract behavior

Roll mappings relate a product, from-contract, to-contract, effective UTC instant, source, reason, and rule (`Calendar`, `Volume`, or `OpenInterest`). The first operational rule is `Volume`: when an explicit reliable volume mapping exists it is used; otherwise selection returns a visible calendar fallback rather than pretending the requested rule was available.

A continuous query always resolves to actual dated-contract bars. At a transition it emits `IsFirstBarAfterRoll` and the previous symbol. Prices are not back-adjusted and aggregation never crosses a contract ID. Provider continuous symbols (`ROOT.c.0`, `ROOT.v.0`, `ROOT.n.0`) are modeled for ingestion, but the persisted canonical bar still belongs to the actual returned contract.

Automatic calculation of volume/open-interest crossover mappings from a daily statistics history is not included yet. Catalog synchronization and explicit mappings provide the extension boundary.

## Bars, timeframes, and aggregation

`MarketBar` stores product/contract identity, timeframe, exact UTC half-open interval, decimal OHLCV, provider provenance, provider update time, quality state, and source ingestion. The database key `(FuturesContractId, Timeframe, OpenTimeUtc)` is unique.

Modeled timeframes are 1s, 1m, 5m, 15m, 1h, 4h, 1d, and 1w. One minute is the canonical intraday persistence path. Requests for 5m, 15m, 1h, and 4h are derived deterministically from 1m. One-second and daily provider schemas are supported by the adapter. A broader retention/materialization policy for 1s/1d/1w is deferred.

Aggregation requires a larger exact multiple of the source period, orders inputs deterministically, rejects duplicates/overlaps, preserves first-open/max-high/min-low/last-close/summed-volume, and carries the worst input quality. Partial buckets are marked `Incomplete`. Contract groups are isolated.

Alignment is explicit:

- `provider-utc`: epoch-aligned UTC buckets.
- `new-york-analytical`: wall-clock buckets anchored at local midnight in `America/New_York`.

The default API analytical view uses New York alignment. Therefore 4H candles begin at 00:00, 04:00, 08:00, 12:00, 16:00, and 20:00 New York time. DST gaps advance to the first valid local minute; ambiguous fallback boundaries choose the larger offset, producing the earlier UTC occurrence. UTC source timestamps and boundaries are always retained.

## Trading day, sessions, and calendar

For NQ/ES/YM, the modeled CME electronic trading day opens at 18:00 New York on the prior calendar date and closes at 17:00 New York on its trading date. The daily 17:00–18:00 interval is a maintenance break. After 18:00, the CME trading date becomes the following New York date. UTC date, New York date, CME trading date, maintenance state, and trading-day state are all exposed as different concepts.

Weekends are closed by default. Persisted overrides can declare closed days, early closes, late opens, or custom windows with an explicit IANA time zone. This is an operational calendar foundation, not a promise that every historical CME holiday is preloaded; production deployments must synchronize/maintain authoritative overrides.

Analytical session labels are configuration-independent reference windows in New York time: Asia (20:00–00:00), London (02:00–05:00), New York pre-market (07:00–09:30), New York AM (09:30–12:00), lunch (12:00–13:30), and New York PM (13:30–16:00). Midnight, 09:30 cash open, 10:00, and noon are named reference times. These labels do not alter exchange session eligibility.

## Quality, gaps, and revisions

Every provider bar is checked for UTC ordering, non-negative volume, non-negative prices, coherent OHLC bounds, and tick alignment. Results are `Valid`, `Suspect`, `Invalid`, or `Incomplete`; invalid stored bars are excluded from chart/replay queries.

Gap detection walks only the expected 1s/1m exchange-session intervals, skips maintenance/weekends/calendar closures, and coalesces adjacent missing opens. Unique persisted gaps have `Open`, `Repairing`, `Resolved`, or `Ignored` status. Repair re-fetches exactly the bounded gap, revalidates the remaining interval, and resolves only when nothing expected is missing.

Identical repeated records are counted as duplicates. A changed provider version creates an append-only `MarketBarRevision` containing the previous values before the current row is revised. Ingestion runs retain provider/range/counts/effective coverage/request ID/status and a safe failure code/reason. No raw credential or provider response is stored.

## Backfills and jobs

Backfill requests are range-limited and chunked by configured maximum days and bar count. Selection can be an explicit dated contract, volume/calendar front month, or provider continuous symbol. Higher intraday requests fetch canonical 1m data. Every run is audited even when it fails.

API commands enqueue a dedicated `MarketDataJob`. The Worker claims jobs with a lease, `FOR UPDATE SKIP LOCKED`, bounded attempts and deterministic backoff. Work can be safely reclaimed after lease expiry; shutdown cancellation is propagated. Catalog sync, historical backfill, gap repair, and synthetic-fixture loading are distinct job types.

## Replay

Replay reads the same roll-aware bar query as charts and emits a deterministic chronological stream of `BarClosedMarketDataEvent` and `ContractRolledMarketDataEvent` values. Speed is an injected delay policy (`Immediate`, `Realtime`, `2x`, `5x`, `10x`) so tests use a no-delay implementation. Replay is internal application infrastructure in this milestone; there is no public WebSocket/SSE transport yet.

## API and Blazor

All market-data endpoints require authentication:

```text
GET  /api/market-data/products
GET  /api/market-data/products/{root}/contracts
GET  /api/market-data/products/{root}/current-contract
GET  /api/market-data/bars
POST /api/market-data/backfills
GET  /api/market-data/backfills/{id}
GET  /api/market-data/ingestions
GET  /api/market-data/gaps
POST /api/market-data/gaps/{id}/repair
GET  /api/market-data/diagnostics
POST /api/market-data/catalog/sync
POST /api/market-data/synthetic-fixture
```

`/market-analysis` is a factual SVG candlestick explorer with root/contract/timeframe selection and visible roll metadata. `/settings/market-data` shows safe provider state, coverage, ingestion/gap health, and operational commands. It never renders the API key.

For local verification, enable `MarketData__SyntheticFixtureEnabled`, restart API and Worker, then use **Load synthetic fixture**. The deterministic dataset is labeled `SYNTHETIC-NOT-MARKET-TRUTH`, includes NQ/ES/YM U6→Z6 bars across overnight/New York sessions, contains one roll boundary, and leaves one known NQ gap. Loading it repeatedly is idempotent.

