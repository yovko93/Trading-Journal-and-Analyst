# TradingCoach architecture

## Modular monolith

TradingCoach remains a .NET 10 modular monolith. Journal writes, broker imports, and Identity share a transactional PostgreSQL boundary, while project references keep framework and transport concerns outside the domain.

```text
Web/API/Worker -> Infrastructure -> Application -> Domain
          API -> Contracts
```

The Domain has no EF, HTTP, Identity, CSV, or hosting dependencies. Application owns use cases and ports. Infrastructure implements Identity persistence, EF Core, PostgreSQL, CsvHelper parsing, symbol normalization, and futures specifications. API and Web remain separately hosted composition roots.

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

The migrations are `InitialTradingJournalSchema`, `AddIdentityAndBrokerImportWorkflow`, `AddWeeklyStatisticsEngine`, and `AddTradeClassificationAndAudit`.

## Trade-classification aggregate and integrity boundary

`ImportedExecution` and its source IDs, hashes, raw normalized row, timestamp, side, quantity, price, commission, and fees remain immutable broker facts. Generated `TradeExecution` rows are a projection of those facts and have no arbitrary update API. Direction, open/close time, weighted prices, quantity, P&L, commission, fees, and execution count remain execution-derived.

`Trade` owns only the safe journal-metadata lifecycle: setup snapshot, session, bias, plan flag, planning prices/risk, notes, tags, mistakes, and review state. It validates review transitions and rejects ordinary mutations while frozen. An explicit GUID metadata version is an EF concurrency token; each user mutation rotates it, while PostgreSQL uses the original value in update predicates. The API exposes only its opaque string representation.

`TradingSetup`, `TradingMistake`, and `Tag` are owned by the authenticated user and use case-insensitive per-user normalized-name uniqueness. They archive instead of deleting historical meaning. `Trade.SetupName` intentionally remains a denormalized display snapshot alongside `TradingSetupId`, so catalog renames do not silently rewrite the journal.

`TradeChangeAudit` is append-only through application APIs. Mutation services serialize controlled, stable field names and relevant before/after values only. They never serialize Identity objects, bearer tokens, raw broker files, or arbitrary request properties. Classification/correction/journal mutation, audit insertion, and weekly stale markers share one database transaction.

The controlled correction boundary accepts only instrument/contract display metadata and a reason. If the proposed root has no known specification or changes USD-per-point behavior, Application rejects it and directs the user to future projection reconciliation. It does not recalculate or mutate broker-derived financial values.

## Weekly invalidation and future AI boundary

Staleness lookup uses trade ID, account ID, persisted UTC review boundaries, calculated status, and an existing snapshot reference. Relevant classification or journal changes set `IsStale`, `StaleSince`, and `StaleReason`; they do not delete calculation children or trigger work. Explicit weekly generation performs the existing atomic replacement and clears stale state only after successful statistics completion.

Weekly input hashing and persisted AI preparation include safe setup/session/bias/plan values, tags, mistake assignments, selected journal metrics, and bounded note/excerpt text with deterministic truncation flags. No provider, prompt, scheduler, or AI execution exists. This keeps a future adapter downstream of a reviewable, privacy-bounded snapshot.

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

## Future AI boundary

`WeeklyReviewAiInput` is an internal, provider-neutral Application model built only from a completed persisted review. It contains safe account metadata, period boundaries, summary metrics, breakdowns, snapshots, deterministic findings, evidence IDs, version, and hash. It contains no email, token, Identity field, or secret. No provider or prompt is implemented.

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

Safe projection rebuilding, other CSV parsers, broker APIs, market data, AI interpretation, scheduling, screenshots UI, and automatic order execution remain separate future milestones.
