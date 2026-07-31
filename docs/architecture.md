# TradingCoach architecture

## Modular monolith

TradingCoach starts as a modular monolith because the journal, review engine, and market-analysis features share a domain and operational lifecycle but do not yet justify distributed deployment. One solution keeps transactions, migrations, local development, and refactoring straightforward while project boundaries prevent accidental coupling. A component can be extracted later if its scaling or release needs become independently measurable.

## Dependency direction

The domain is the center and references no application framework or persistence package. Application references Domain and defines use cases plus the `ITradingCoachDbContext` and `IClock` ports. Infrastructure references Application and Domain to provide PostgreSQL/EF Core and system-time adapters. API, Web, and Worker are hosts. Contracts remains transport-focused, and API maps between contract enums/models and application models.

This direction prevents HTTP, EF Core, PostgreSQL, or future AI SDK details from becoming domain concerns.

## Domain boundaries

The initial journal model has these boundaries:

- `TradingAccount` is the ownership and reporting boundary for trades, imports, and weekly reviews.
- `Trade` is a logical trading decision and aggregate for executions, journal entries, screenshots, and tags.
- `ImportBatch` records import lifecycle and reconciliation counts without assuming a parser or broker API.
- `WeeklyReview` owns generated findings. Each finding can cite trades through `WeeklyReviewTradeReference`.
- `AgentRun` is provider-neutral operational metadata for future auditable agent execution.

Tags are user-scoped, not account-scoped, so a user's taxonomy can span multiple accounts. Their persisted normalized name enforces case-insensitive uniqueness per user consistently across queries and constraints.

## Logical trades and executions

A logical trade can scale in, scale out, and receive partial broker fills. A single entry and exit price would discard that source evidence and make commission, fee, quantity, and timing reconciliation unreliable. `TradeExecution` therefore stores every fill with decimal price/quantity and an explicit execution role. Average entry/exit prices and realized statistics will later be calculated from these fills rather than treated as authoritative input.

The aggregate prevents trade direction from changing once executions exist, avoiding reinterpretation of already-recorded evidence.

## Traceable AI findings

`WeeklyReviewTradeReference` links a review finding to each supporting trade with a composite key. Future AI output must be converted into structured findings and citations instead of being saved only as prose. This makes conclusions inspectable, lets the UI navigate from advice to evidence, and supports later evaluation of prompt/model versions recorded by `AgentRun`.

`RawAnalysisJson` is retained as an audit payload, but structured findings and references remain the product-facing source of truth.

## Persistence decisions

- PostgreSQL `timestamptz` values receive UTC-normalized `DateTimeOffset` values.
- Prices use precision `(18,6)`, quantities `(18,4)`, money `(18,2)`, and ratios/percentages `(10,4)`.
- Join entities have composite primary keys.
- Account-to-history relationships restrict deletion; aggregate-owned details cascade intentionally.
- Frequently used account/date, instrument/date, type/date, and normalized-name paths are indexed.
- The initial migration is named `InitialTradingJournalSchema`.

## Extension points

- Broker import: add parser implementations and an orchestration service around `ImportBatch`; parsers should emit normalized execution candidates without depending on EF entities.
- AI providers: add an application port for provider calls and Infrastructure adapters. Persist `AgentRun` metadata and require structured outputs to cite trade IDs.
- Market data: add a provider-neutral market-data port and separate analysis domain. Do not attach provider payloads directly to journal entities.
- Scheduling: host future orchestrators in `TradingCoach.Worker`. The current background service waits for cancellation and performs no polling.
- Screenshots: add an object-storage port while keeping `TradeScreenshot.StoragePath` provider-neutral.

Authentication and user resolution should be introduced before exposing journal writes beyond trusted local development. API request `UserId` fields are temporary milestone scaffolding, not an authorization design.
