# TradingCoach architecture

## Modular monolith

TradingCoach remains a .NET 10 modular monolith. Journal writes, broker imports, and Identity share a transactional PostgreSQL boundary, while project references keep framework and transport concerns outside the domain.

```text
Web/API/Worker -> Infrastructure -> Application -> Domain
          API -> Contracts
```

The Domain has no EF, HTTP, Identity, CSV, OpenAI, or hosting dependencies. Application owns use cases and provider-neutral ports. Infrastructure implements Identity persistence, EF Core, PostgreSQL, CsvHelper parsing, symbol normalization, futures specifications, prompt resources, and the official OpenAI SDK adapter. API, Web, and Worker remain separately hosted composition roots.

## Identity integration

`TradingCoachDbContext` derives from `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`, so Identity and journal changes share one database and migration history. Identity tables use explicit snake-case names. `ApplicationUser` extends `IdentityUser<Guid>` with creation and last-login timestamps without exposing hashes, stamps, or token internals.

The API uses `AddIdentityApiEndpoints<ApplicationUser>` for framework bearer access/refresh tokens and Identity's password hashing and lockout behavior. The exact authentication surface is `/api/auth/register`, `/login`, `/refresh`, `/logout`, and `/me`.

Application code depends only on `ICurrentUser`. `HttpCurrentUser` lives at the API boundary and resolves claims from `HttpContext`. This prevents HTTP dependencies from flowing inward.

The separate Blazor app stores opaque access and refresh tokens in browser session storage. Authentication-dependent interactive components disable prerendering, attach bearer tokens to API requests, and attempt a refresh after `401`. Tokens are not logged, persisted in local storage, or placed in URLs.

## Authenticated ownership boundary

`TradingAccount.UserId` is set from `ICurrentUser`, never from a request payload. Account queries filter by user. Trade ownership is resolved through its account. Import routes validate the account and user together. Writes to executions and journal entries first resolve an owned trade.

Both controllers and Application services enforce the boundary: `[Authorize]` gives an early `401`, while scoped use cases prevent accidental unprotected composition elsewhere. An unowned ID resolves to `null` and becomes `404`, avoiding a resource-existence side channel.

Identity foreign keys restrict deletion of users that own accounts or tags. Account-to-trade/import history relationships also restrict deletion. Audit history is not removed by an accidental account cascade.

For an upgrade from milestone one, the migration inserts locked placeholder Identity rows for synthetic account/tag owner IDs before adding foreign keys. They have no login credentials. This preserves disposable legacy evidence without assigning it to a newly registered user or weakening the ownership boundary.

## Immutable imported executions

`ImportBatch` represents one file operation. `ImportedExecution` represents one successfully normalized broker fact. Source fields—instrument, contract, side, price, quantity, time, costs, external IDs, canonical key, row hash, and raw JSON—have no mutation API. Only processing outcome metadata can transition once from `Parsed` to `Grouped`, `Duplicate`, or `Skipped`.

Invalid CSV rows are retained separately as `ImportRowError` because a row missing required facts cannot honestly be represented as a normalized execution. Both record types feed the same paginated row API.

Imported facts and journal projections are deliberately separate:

- broker facts provide auditability and idempotency
- `Trade` and `TradeExecution` provide editable journal/reporting projections
- future correction or rebuild work can create a new projection without rewriting source evidence

`TradeExecution.ImportedExecutionId` creates a one-to-many trace from one imported fill to generated fragments. `ImportedExecution.TradeExecutionId` identifies the primary fragment for ordinary navigation. Restrictive delete rules protect source history and prevent cascade cycles.

## Import batch lifecycle

The synchronous MVP workflow uses an explicit database transaction:

1. authenticate and resolve the owned account
2. buffer the bounded stream once while calculating SHA-256
3. find an existing non-failed batch by account, source, and file hash
4. insert a `Processing` batch
5. parse valid rows and row errors independently
6. calculate canonical source keys and mark execution duplicates
7. persist normalized facts
8. deterministically group remaining rows
9. update counters and finish as `Completed`, `CompletedWithErrors`, or `Failed`
10. commit

A fatal readable-document error is persisted as a failed batch where the database remains available. Handled row errors never leave a batch in `Processing`.

## File and execution idempotency

File hash is SHA-256 over exact uploaded bytes, independent of filename. PostgreSQL enforces a filtered unique index on `(trading_account_id, source, file_hash)` for non-failed batches.

`SourceExecutionKey` is another SHA-256 value:

- with external ID: account + source + external execution ID
- without external ID: account + source + contract/instrument + side + normalized decimal quantity/price/costs + UTC timestamp + optional order ID

Canonical values use invariant culture. Duplicate outcomes remain in the row ledger but are excluded from the filtered uniqueness constraint; the first non-duplicate fact remains database-unique across requests and process restarts.

## Broker CSV parsing

The Application defines `IBrokerTradeFileParser`; Infrastructure provides source-specific CsvHelper implementations for Tradovate and Topstep. Header matching is alias-based after case, whitespace, and punctuation normalization. Conflicting semantic matches are fatal instead of guessed. Individual validation failures do not discard valid rows.

Tradovate execution and matched-fill Performance exports normalize broker fills directly. Topstep trade exports synthesize an entry and exit execution per source row, preserve costs on the exit, and then pass through the same signed-position projection. Import source is explicit in the command, API route, file hash scope, source-execution hash, persisted batch, and UI history.

`IInstrumentNormalizer` preserves a normalized futures root and exact contract. Timestamp normalization never uses the server's local zone: offsets are honored, and naive timestamps require an explicit source time zone with DST ambiguity/gap checks.

## Deterministic logical-trade projection

Rows partition by account and contract (falling back to root instrument), then sort by execution UTC time, source row, and source key. Buy quantity is positive and sell quantity is negative.

- flat → non-zero creates an `Entry`
- same sign increases exposure as `ScaleIn`
- opposite sign below open quantity is `ScaleOut`
- exact opposite quantity is `Exit`
- oversized opposite quantity splits into closing and reversed opening fragments

Reversal commission and fees are allocated in proportion to fragment quantity. Both fragments retain the imported source ID. The implementation never drops the residual quantity.

Existing open imported trades seed the signed position. A new execution before that trade's latest execution becomes `OUT_OF_ORDER_EXECUTION`. Automatic historical rebuilding is deferred because existing trades may contain journal entries, tags, screenshots, or user corrections; silently replacing those projections would be destructive.

## Trade calculations

Executions remain authoritative. Average entry and exit are weighted response values, not single prices stored on `Trade`. Realized P&L uses chronological average-open-cost arithmetic and decimal values. Commission and fees are subtracted from gross P&L.

`IFuturesContractSpecificationProvider` centralizes USD point values for NQ (20), MNQ (2), ES (50), MES (5), YM (5), and MYM (0.50). Unknown instruments remain groupable and expose `null` gross/net P&L instead of an invented multiplier.

## Persistence and query design

- PostgreSQL `timestamptz` receives UTC `DateTimeOffset`
- prices `(18,6)`, quantities `(18,4)`, imported costs `(18,6)`, journal money `(18,2)`
- JSON audit payloads use `jsonb`
- file and source-key uniqueness is database-backed
- batch/status/date, imported row, account/contract/time, trade account/contract/time, and open-trade paths are indexed
- trade list queries include executions in a split query, filter/page in PostgreSQL, and calculate DTO statistics without N+1 calls
- row and trade page sizes are bounded to 100

The migrations are `InitialTradingJournalSchema`, `AddIdentityAndBrokerImportWorkflow`, `AddWeeklyStatisticsEngine`, `AddTradeClassificationAndAudit`, `AddWeeklyAiReviewAgent`, `AddWeeklyAutomationAndNotifications`, `AddMarketDataFoundation`, `AddDeterministicIctEngine`, `AddIctAiMarketAnalyst`, and `AddLiveMarketDataPipeline`.

## Trade-classification aggregate and integrity boundary

`ImportedExecution` and its source IDs, hashes, raw normalized row, timestamp, side, quantity, price, commission, and fees remain immutable broker facts. Generated `TradeExecution` rows are a projection of those facts and have no arbitrary update API. Direction, open/close time, weighted prices, quantity, P&L, commission, fees, and execution count remain execution-derived.

`Trade` owns only the safe journal-metadata lifecycle: setup snapshot, session, bias, plan flag, planning prices/risk, notes, tags, mistakes, and review state. It validates review transitions and rejects ordinary mutations while frozen. An explicit GUID metadata version is an EF concurrency token; each user mutation rotates it, while PostgreSQL uses the original value in update predicates. The API exposes only its opaque string representation.

`TradingSetup`, `TradingMistake`, and `Tag` are owned by the authenticated user and use case-insensitive per-user normalized-name uniqueness. They archive instead of deleting historical meaning. `Trade.SetupName` intentionally remains a denormalized display snapshot alongside `TradingSetupId`, so catalog renames do not silently rewrite the journal.

`TradeChangeAudit` is append-only through application APIs. Mutation services serialize controlled, stable field names and relevant before/after values only. They never serialize Identity objects, bearer tokens, raw broker files, or arbitrary request properties. Classification/correction/journal mutation, audit insertion, and weekly stale markers share one database transaction.

The controlled correction boundary accepts only instrument/contract display metadata and a reason. If the proposed root has no known specification or changes USD-per-point behavior, Application rejects it and directs the user to future projection reconciliation. It does not recalculate or mutate broker-derived financial values.

## Weekly invalidation and AI boundary

Staleness lookup uses trade ID, account ID, persisted UTC review boundaries, calculated status, and an existing snapshot reference. Relevant classification or journal changes set `IsStale`, `StaleSince`, and `StaleReason`; they do not delete calculation children or trigger work. Explicit weekly generation performs the existing atomic replacement and clears stale state only after successful statistics completion.

Weekly input hashing and persisted AI preparation include safe setup/session/bias/plan values, tags, mistake assignments, selected journal metrics, and bounded note/excerpt text with deterministic truncation flags. Provider execution is strictly downstream of a current, completed snapshot. A stale, calculating, failed, hashless, or zero-trade review is rejected before queueing.

## Weekly statistics calculation boundary

Weekly analytics remain inside Application. `WeeklyReviewService` owns authentication, account scoping, eligibility queries, and the transaction, while five pure deterministic components own statistics, equity points, constrained breakdowns, objective patterns, and canonical input hashing. EF Core and HTTP are absent from these calculators. Trade-level realized values are recalculated from executions through the existing `TradeStatisticsCalculator` before snapshot creation.

The week boundary resolver takes an explicit IANA time zone, requires Monday, creates local Monday 00:00 and exclusive next-Monday 00:00 boundaries, and converts each independently to UTC. The query selects only owned, closed trades by `ClosedAt`. This is a realized-performance boundary: opening time does not determine the accounting week.

## Persistent weekly snapshots

`WeeklyReview` stores summary metrics, period metadata, `weekly-statistics-v1`, an input SHA-256, lifecycle status, timestamps, and warnings. It owns four calculation projections:

- `WeeklyReviewTradeSnapshot`: immutable metric and selected journal values used by the calculation, with a restrictive source-trade reference
- `WeeklyReviewBreakdown`: one constrained dimension/key aggregate, unique within a review
- `WeeklyReviewEquityPoint`: deterministic close-order cumulative P&L and drawdown, unique by sequence
- statistics-engine `WeeklyReviewFinding` records with restrictive source-trade evidence links

These rows preserve what the review calculated even when source trade journal fields later change. Details are served from persisted children, not recomputed from mutable trades.

Journal selection is deterministic: latest non-neutral post-trade emotion, otherwise latest non-neutral emotion; latest pre-trade confidence; latest post-trade discipline. Free text is never interpreted.

## Equity, breakdowns, and findings

The equity curve starts at zero and orders trades by close time, open time, then trade ID. Drawdown is stored as zero or negative. The summary exposes the absolute maximum magnitude. Percentage drawdown is null until a reliable balance immediately before the first included trade is available.

Breakdown dimensions are a strongly typed fixed set: instrument, contract, setup, session, weekday, entry hour, exit hour, direction, plan adherence, and emotion. Setup keys trim whitespace and use invariant uppercase; empty values become `UNSPECIFIED`.

`FindingSource` separates `StatisticsEngine`, future `AiAgent`, and `Manual` records. The statistics detector applies configurable minimum samples, loss concentration, same-day count, streak, and materiality thresholds. Findings use observational wording and always retain supporting source trade IDs where evidence exists.

## Input hashing and recalculation

The input hash is SHA-256 over length-prefixed, invariant, explicitly ordered fields. It includes trade identity and timing, classification, execution-derived money and quantity, R, duration, plan adherence, and selected journal metrics. JSON serializer ordering is not part of the hash contract.

Matching version and hash return the completed review without new children. Changed inputs are fully calculated in memory before mutation. Inside one transaction, calculation-owned children are deleted in dependency order and replacements are inserted; manual and future AI findings remain. A rollback restores the previous snapshot if persistence fails.

An in-memory calculation exception records a safe failed status when the database remains available. Calculation happens before child deletion, so an existing review retains its prior snapshot children; replacement persistence failures are transactionally rolled back.

## Weekly AI review architecture

The execution path is intentionally one-way:

```text
immutable executions and owned journal data
  -> deterministic weekly statistics
  -> persisted weekly trade snapshots
  -> bounded WeeklyReviewAiInput
  -> immutable versioned prompt + strict JSON Schema
  -> IWeeklyReviewAiProvider
  -> OpenAI Responses API (Worker only)
  -> strict deserialization + semantic validation
  -> immutable AI analysis/findings/evidence
```

`WeeklyReviewAiInput` and the provider request/result types live in Application and contain no SDK types. Infrastructure's `OpenAiWeeklyReviewAiProvider` is the only OpenAI-specific adapter. It uses the official Responses client, text input, strict JSON Schema text output, `store=false`, no tools, no previous response/conversation state, bounded output tokens, and a client request ID. The Blazor client never calls OpenAI and never receives a provider credential.

The AI is interpretation only. It cannot recalculate P&L, win rate, expectancy, drawdown, or another authoritative metric; change a trade/snapshot; overwrite a statistics-engine finding; predict direction; produce a live entry signal; or place an order. Application semantic validation rejects evidence/safety violations even after the provider's strict shape validation.

### Input privacy and canonical identity

The preview and queue paths call the same input builder. Per-request flags select trade notes, journal excerpts, setup descriptions, and mistake notes; English/Bulgarian output is part of the analysis identity. Text is trimmed and limited per field and globally by Unicode scalar count. Trades and collections have stable ordering. User text remains JSON data between explicit delimiters and is never concatenated into provider instructions.

The weekly input hash identifies deterministic calculation inputs. The distinct `AiInputHash` length-prefix-hashes the review ID/hash/version, prompt/schema versions and content hashes, model, language/privacy flags, and exact bounded JSON. `AnalysisKey` adds the same effective configuration for idempotency. Neither hash contains a secret.

### Durable queue, leases, and retry

The API transaction inserts one `AgentRun` and one `WeeklyReviewAiAnalysis` in `Pending`. The Worker polls only when enabled and atomically claims one eligible PostgreSQL row with `FOR UPDATE SKIP LOCKED`. Claiming increments the bounded attempt count and records owner/acquisition/expiry plus a per-attempt client request ID. A valid lease cannot be stolen; an expired Running lease can be reclaimed. No database transaction remains open during the provider call.

On success, the Worker rechecks lease and weekly-review identity, then commits the completed analysis, token/cost/provider metadata, AI findings, and source-trade references in one transaction. A transient provider category schedules exponential backoff with bounded deterministic jitter while attempts remain. Permanent errors and exhausted attempts become `Failed`. Pending work may be cancelled; explicit retry resets only a failed analysis. Application shutdown cancellation is honored, while an abandoned lease becomes recoverable.

### Prompt, schema, and validation

`weekly-review-v1` prompt assets and `weekly-review-output-v1` JSON Schema are immutable embedded resources. Startup fails for a missing configured version. Every run stores both versions and SHA-256 content hashes. Behavior or contract changes require a new version.

The schema rejects additional properties and constrains statuses, assessments, severities, confidence, evidence syntax, numeric priorities, and array sizes with the current supported strict-schema subset. Application validation applies prose string bounds. Every insight and priority must cite at least one source `TradeId` from `WeeklyReviewTradeSnapshot`; snapshot IDs are never mixed into this contract. Semantic validation checks schema version, evidence membership/uniqueness, required and bounded text, enums, counts, priority ordering, repeated insights, small-sample limitations/confidence, unsupported financial claims, statistical-significance/causation language, profit guarantees/targets, prompt disclosure, and specific future entry instructions.

The first semantically invalid output permits one repair request with the same authoritative input and structured validation errors. Repair has its own client request ID suffix but remains within the same `AgentRun` attempt. A second invalid output is retained only as a safe validation summary on a failed analysis; it never creates findings or a completed raw output.

### Immutability and supersession

Completed `WeeklyReviewAiAnalysis` records retain exact bounded input, validated output, prompt/schema/model identity, privacy flags, provider IDs, timestamps, token usage, estimated cost, and repair state. AI findings use `FindingSource.AiAgent` and point back to their analysis; evidence references use the same source trade IDs supplied to the model. Deterministic and AI findings have separate ownership and replacement rules.

A newly completed generation supersedes the previous current analysis instead of overwriting it. Weekly recalculation marks old current AI output `Superseded` before replacing deterministic calculation children. The analysis, validated JSON, AI findings, and trade evidence remain queryable as history. A new weekly hash allows a new current analysis.

## Durable weekly automation

Weekly automation is an opt-in orchestration boundary above deterministic statistics and the existing AI queue:

```text
WeeklyReviewAutomationSettings
  -> IWeeklyScheduleCalculator
  -> ScheduledJob (GenerateWeeklyReview)
  -> WeeklyAutomationRun
  -> IWeeklyReviewService
  -> optional existing AgentRun
  -> UserNotification
  -> optional ScheduledJob (DispatchNotification)
```

The pure calculator resolves configured IANA wall-clock schedules without server-local time. It advances DST-gap times to the first valid minute and chooses the larger offset for an ambiguous time, producing the earlier UTC occurrence. It always associates an occurrence with the previous completed Monday-to-Sunday week.

The Worker has three independent cancellation-aware loops: schedule discovery, scheduled-job execution, and AI `AgentRun` execution. Disabling OpenAI stops only the AI loop; deterministic automation and notification delivery remain available. A catch-up window schedules the most recent missed occurrence without creating unbounded history.

`ScheduledJob` and `AgentRun` remain distinct. `ScheduledJob` owns coarse orchestration and external notification delivery; `AgentRun` owns one versioned provider analysis. Both use PostgreSQL `FOR UPDATE SKIP LOCKED`, bounded attempts, owner/expiry leases, reclaim after expiry, and no long transaction around external work. They are not generalized into an enterprise bus.

The schedule key SHA-256-hashes user, selected account, settings, week, and job type. A database unique index plus atomic run/job insertion provides concurrency-safe idempotency. `WeeklyAutomationRun` records per-account stage/result IDs and partial success. One account failure does not block another.

Statistics remain authoritative. Existing current reviews are reused; changed/stale input is recalculated through `IWeeklyReviewService`. Zero-trade, AI-disabled, missing-pricing/budget, daily-limit, and permanent AI failure states retain usable statistics as `CompletedWithoutAi`. AI completion updates the associated automation run only after the existing `AgentRun` reaches a terminal state.

## Notification and telemetry architecture

`UserNotification` is the controlled, user-owned source record. `NotificationDelivery` tracks each channel, attempt, next retry, safe failure, and provider ID. In-app persistence commits before an email job runs. The development logging provider masks recipients and never logs secrets or journal text. External failure cannot roll back review success.

The telemetry query aggregates only the authenticated user's persisted AI analyses and `AgentRun` operational fields. It exposes counts, completion/failure rates, retry/repair rates, tokens, durations, model/failure grouping, and approved-price estimates—never prompt or journal content. Missing cost data makes a total unavailable rather than presenting a partial sum as complete.

Monthly monetary enforcement is fail-open when pricing is missing or incomplete, while the non-monetary automatic daily limit remains active. Manual, deliberate AI requests are outside the automatic-run count.

ICT analysis remains a separate bounded context and durable queue. The weekly scheduler contains no market direction, signal, or order-execution extension points.

## Security and reliability

- multipart requests and browser file reads are limited to 20 MB by default
- extension is validated in addition to content handling; content type is not trusted
- filenames are reduced to their final path segment before storage/display
- raw CSV values are serialized data, never HTML or executable spreadsheet content
- Problem Details hides production exception details
- bearer tokens are never logged
- cancellation flows through parsing, database calls, and HTTP handlers
- imports use explicit transaction boundaries and durable constraints rather than process-memory idempotency

## Deferred extension points

Safe projection rebuilding, other CSV parsers, broker APIs, screenshot analysis, production email adapters, billing, live ICT alerts, and automatic order execution remain separate future milestones.

## Market-data bounded context

Market data is global reference/time-series data; it is not duplicated per user. Authentication protects the API, while all authenticated users read the same canonical products, contracts, roll mappings, bars, calendar overrides, ingestion audit, and gaps. Only the requester identity on an operational job/run is user-linked.

```text
Databento Historical HTTP (Infrastructure)
  -> IHistoricalMarketDataProvider (Application port)
  -> catalog sync / bounded backfill / gap repair
  -> canonical products + dated contracts + 1m bars (PostgreSQL)
  -> deterministic aggregation / roll-aware query / replay
  -> authenticated API
  -> Blazor candlestick explorer and diagnostics
```

The provider boundary exposes capabilities explicitly. Provider-specific dataset names, symbology, instrument IDs, retry semantics, Basic authentication, and JSONL parsing remain in Infrastructure. Domain/Application own canonical NQ/ES/YM specifications, dated-contract identity, roll semantics, validation, timeframes, candle alignment, calendars, gaps, auditing, and replay. This keeps another historical provider replaceable without rewriting consumers.

One-minute bars are the canonical intraday persistence layer for the first production path. Five-minute, fifteen-minute, one-hour, and four-hour candles are deterministic derived views; one-second, one-day, and one-week are modeled but require provider/storage policy before broad production use. Bars never aggregate across contract IDs. Continuous queries select actual dated-contract bars using persisted roll mappings and emit a visible roll marker; they do not create an adjusted synthetic price history.

Operational work uses a dedicated `MarketDataJob` queue rather than overloading weekly `ScheduledJob` or AI `AgentRun`. Claims use PostgreSQL `FOR UPDATE SKIP LOCKED`, leases, bounded attempts, explicit next-attempt times, safe error codes, progress, and cancellation-aware processors. Provider calls occur outside long database transactions. Unique constraints make catalog identities, roll boundaries, and `(contract, timeframe, open UTC)` bars concurrency-safe.

See [market-data.md](market-data.md), [databento.md](databento.md), and [market-data-licensing.md](market-data-licensing.md).

## Deterministic ICT bounded context

ICT analysis consumes the market-data context but does not own or rewrite it:

```text
canonical 1m NQ/ES/YM bars + rolls + gaps + CME calendar
  -> roll-aware multi-timeframe analysis input
  -> versioned pure detector pipeline
  -> evidence-linked features and warnings
  -> deterministic scenarios and outcomes
  -> owner-scoped API
  -> Blazor overlays, context, and model library
```

Application owns detector ports and implementations, analysis/replay orchestration, input hashing, scoring, and historical outcome evaluation. Domain owns run, feature, pool, session, warning, scenario, and outcome invariants. Infrastructure owns EF mappings, PostgreSQL leases and indexes, configuration binding, and revision-triggered staleness. Contracts/API expose transport models; Web renders persisted results. No detector depends on EF, HTTP, UI, or AI.

`IctAnalysisRun` is a dedicated durable queue, not a reuse of `MarketDataJob`, weekly `ScheduledJob`, or AI `AgentRun`. The API hashes effective data/configuration before enqueueing. The Worker claims with `FOR UPDATE SKIP LOCKED`, a bounded lease, reclaim-after-expiry, and attempt limit. Calculation occurs outside the claim transaction; one persistence transaction commits all feature evidence, pools, sessions, warnings, scenarios, factors, objectives, outcomes, and terminal run state.

The common `IctFeature` table keeps typed concept, instrument/contract/timeframe, direction, detection/confirmation/invalidation, price or zone, state, strength, detector identity, and structured evidence. Join tables retain canonical bar roles, source-feature lineage, and scenario usage. Typed companion tables are limited to concepts whose lifecycle/query shape needs them. This avoids one table per detector while preserving auditability.

No-look-ahead is a timestamp boundary, not a UI convention. Right-confirmed swings do not exist until the final right bar closes; downstream detectors filter by confirmation time. Replay consumes bar-close events per NQ/ES/YM stream, records instrument/timeframe/session state, and refuses final computation if its canonical loader returns an unobserved base bar. Batch and replay share one pipeline and canonical-key parity tests. Gap, incomplete-session, insufficient-history, missing-SMT-comparable, and roll decisions produce persisted warnings.

Market data is global, while analysis runs and all result endpoints are owner-scoped. A completed hash is reused only for the same owner. Canonical source revisions retain the old result but mark overlapping runs stale; the next calculation gets a different market-data and analysis hash.

The coordinated live NQ/ES/YM source now feeds the same canonical-bar and deterministic detection boundary without changing detector rules. It does not publish alerts or execute trades. AI remains downstream of persisted features/evidence only and cannot manufacture, mutate, or become authoritative for features, scenario scores, or historical outcomes.

See [ict-engine.md](ict-engine.md) for exact `ict-v1` definitions and [ict-scenarios.md](ict-scenarios.md) for model/scoring rules.

## Evidence-grounded historical ICT AI analyst

The AI market analyst is strictly downstream of persisted deterministic evidence:

```text
canonical market data
  -> deterministic ICT runs/features/scenarios
  -> historical AsOfUtc reconstruction for NQ + ES + YM
  -> bounded canonical AI input and SHA-256 identity
  -> durable AgentRun (DailyMarketAnalysis)
  -> Responses API strict output (store=false, no tools)
  -> exact ID/decimal semantic validation and one repair
  -> owner-scoped versioned result/history
```

Application owns source resolution, as-of state reconstruction, canonical input, idempotency, output evidence validation, and orchestration. Domain owns analysis/source lifecycle invariants. Infrastructure reuses the official provider adapter, prompt-resource hashing, EF/PostgreSQL leasing, cost catalog, and error mapping. API exposes preview/queue/history/status/evidence operations. Web labels deterministic values as authoritative and AI text as interpretation.

The input builder removes later feature transitions and all scenario outcome/performance fields. It selects only `Watching`, `Eligible`, and `Triggered` scenarios as they existed at the timestamp. The validator prevents a `Watching` scenario from becoming actionable and performs exact decimal comparison for entries, invalidations, objectives, and liquidity draws. Bar revisions and deterministic recalculation propagate staleness through normalized source-run links without deleting research history.

External dispatch has a separate market-data licensing attestation in addition to the feature switch. Preview stays local. The live-data loop terminates at the same canonical-bar/ICT boundary and never invokes AI automatically. See [ict-ai-market-analysis.md](ict-ai-market-analysis.md).

## Coordinated live market-data boundary

The Worker owns one optional PostgreSQL-leased Databento Raw connection for the coordinated `NQ.FUT`, `ES.FUT`, and `YM.FUT` parent subscription. Infrastructure owns TCP, CRAM, bounded DBN v3 decoding, and provider configuration. Application owns backpressure, mapping, event-time ordering, replay deduplication, recovery, trade candles, freshness/latency, persistence orchestration, and bounded ICT refresh. Domain owns live sessions, cursors, leases, diagnostics, and revision invariants. API/Web expose authenticated read-only monitoring.

Canonical one-minute persistence is shared with historical backfill. Live corrections create the same revision history and staleness propagation; derived 2m/5m/15m/1h views and ICT use the same deterministic services. A durable cursor advances only after bar persistence. Recent reconnects use Raw intraday replay; aged-out cursors use the historical adapter. See [live-market-data.md](live-market-data.md).
