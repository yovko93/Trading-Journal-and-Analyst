# TradingCoach

TradingCoach is a .NET 10 modular monolith for an authenticated futures trading journal. It imports Tradovate and Topstep CSV files into immutable broker facts, deterministically projects fills into logical trades, creates reproducible weekly realized-performance snapshots, can durably schedule evidence-linked weekly AI interpretations and notifications, and includes provider-neutral CME index-futures data plus a deterministic, evidence-linked ICT research engine.

## Current milestone

Implemented:

- ASP.NET Core Identity with `Guid` users and roles
- Identity bearer access and refresh tokens for the separate Blazor Web app
- authenticated ownership of trading accounts, trades, executions, journal entries, and imports
- Tradovate and Topstep CSV upload, validation, SHA-256 file hashing, and row-level audit history
- database-backed execution idempotency
- signed-position grouping with scale-in, scale-out, close, and reversal splitting
- point-value P&L for NQ, MNQ, ES, MES, YM, and MYM
- interactive Blazor registration, login, logout, accounts, imports, import rows, trades, and trade details
- deterministic weekly statistics, persistent trade snapshots, breakdowns, equity curves, findings, and safe recalculation
- interactive weekly-review generation, history, details, and a persisted-equity SVG chart
- safe trade classification with reusable setups, tags, mistake definitions, journal editing, review/freeze lifecycle, and controlled logical corrections
- explicit optimistic concurrency, append-only trade audit history, and weekly-review stale/recalculation workflow
- PostgreSQL migrations and automated tests, including real PostgreSQL Testcontainers tests
- exact, privacy-controlled weekly AI input preview with deterministic bounds and hashing
- a durable `AgentRun` queue processed by `TradingCoach.Worker` with leases, bounded retries, and explicit cancellation
- the official OpenAI .NET SDK Responses API with `store=false`, no tools, strict versioned Structured Outputs, semantic validation, and one repair attempt
- immutable AI analysis history, source-trade evidence links, token/cost metadata, English/Bulgarian output, and a complete Blazor AI Review workflow
- opt-in per-user, multi-account weekly automation with IANA time-zone/DST-safe scheduling and bounded catch-up
- PostgreSQL-backed `ScheduledJob` leases, orchestration history, idempotent schedule keys, retries, and partial-success handling
- authoritative in-app notifications, a development-safe logging email provider, delivery tracking, and bounded email retries
- configurable approved AI pricing, monthly budget and daily automatic-call guardrails, plus user-scoped AI telemetry
- Blazor automation settings/history, notification center/bell, and AI usage dashboard
- canonical NQ, ES, and YM products plus dated CME futures contracts and versioned provider identities
- an isolated Databento Historical HTTP adapter for definitions and OHLCV bars, disabled by default and configured only through environment/configuration
- idempotent PostgreSQL OHLCV persistence, revisions, ingestion audit, gap tracking/repair jobs, roll mappings, and bounded background processing
- deterministic 1m-to-5m/15m/1h/4h aggregation, explicit UTC/New York alignment, CME-style trading-day/session/calendar handling, and replay events
- authenticated market-data APIs, an SVG candlestick explorer, operational diagnostics/settings, and a deterministic synthetic local fixture
- a versioned `ict-v1` NQ/ES/YM engine for strict swings, reference liquidity, sweeps, displacement, FVG/IFVG, BOS/MSS, CISD, order blocks, breakers, dealing ranges, premium/discount, OTE, and relative SMT
- durable ICT analysis leases, input hashes, source-bar evidence, lifecycle timestamps, warnings, scenario factors/objectives/outcomes, staleness after bar revisions, replay parity, and owner-scoped APIs
- interactive ICT overlays, scenario cards, timestamp context, and a browsable model library in the Blazor application
- a disabled-by-default coordinated Databento Raw TCP/DBN v3 pipeline for NQ/ES/YM trades, event-time 1m candles, replay recovery, leader failover, freshness/latency diagnostics, 2m support, and incremental deterministic ICT context

Broker APIs, screenshots, tool calling, push/SMS/chat notifications, live alerts, and automatic execution remain intentionally out of scope. ICT output is deterministic research context, not financial advice or an execution signal.

## Architecture

Dependencies point inward:

```text
Web/API/Worker -> Infrastructure -> Application -> Domain
          API -> Contracts
```

- `TradingCoach.Domain`: entities, enums, and invariants
- `TradingCoach.Application`: use cases, ownership boundary, parser/grouping ports, deterministic grouping, and calculations
- `TradingCoach.Infrastructure`: EF Core/PostgreSQL, Identity stores, CSV parsers, symbol normalization, contract specifications, versioned prompt assets, and the OpenAI adapter
- `TradingCoach.Contracts`: transport-only API request and response models
- `TradingCoach.Api`: bearer authentication, authorization, upload limits, Problem Details, health, and HTTP endpoints
- `TradingCoach.Web`: separate interactive Blazor server app that calls the API
- `TradingCoach.Worker`: cancellation-aware scheduler plus durable scheduled-job and weekly AI queue processors

See [docs/architecture.md](docs/architecture.md), [docs/market-data.md](docs/market-data.md), [docs/live-market-data.md](docs/live-market-data.md), [docs/ict-engine.md](docs/ict-engine.md), [docs/ict-scenarios.md](docs/ict-scenarios.md), [docs/databento.md](docs/databento.md), [docs/market-data-licensing.md](docs/market-data-licensing.md), [docs/weekly-automation.md](docs/weekly-automation.md), [docs/notifications.md](docs/notifications.md), [docs/weekly-ai-review.md](docs/weekly-ai-review.md), [docs/trade-classification.md](docs/trade-classification.md), [docs/tradovate-import.md](docs/tradovate-import.md), [docs/topstep-import.md](docs/topstep-import.md), and [docs/weekly-statistics.md](docs/weekly-statistics.md).

## Prerequisites

- .NET SDK 10.0.302 or a compatible newer .NET 10 SDK
- Docker Desktop or another Docker Engine with Compose v2

## Local setup

Start PostgreSQL:

```powershell
docker compose up -d postgres
docker compose ps
```

Restore and apply all migrations:

```powershell
dotnet tool restore
dotnet restore TradingCoach.sln
dotnet ef database update --project src/TradingCoach.Infrastructure --startup-project src/TradingCoach.Infrastructure
```

The migrations are:

1. `InitialTradingJournalSchema`
2. `AddIdentityAndBrokerImportWorkflow`
3. `AddWeeklyStatisticsEngine`
4. `AddTradeClassificationAndAudit`
5. `AddWeeklyAiReviewAgent`
6. `AddWeeklyAutomationAndNotifications`
7. `AddMarketDataFoundation`
8. `AddDeterministicIctEngine`
9. `AddIctAiMarketAnalyst`
10. `AddLiveMarketDataPipeline`

The second migration adds Identity foreign keys to existing ownership fields. To preserve milestone-one rows, it creates locked placeholder Identity principals for any legacy synthetic owner IDs before adding the constraints. These placeholders have no username, email, or password and cannot log in; existing rows remain intact but inaccessible until a future explicit ownership-reassignment workflow. No database reset is required.

Run the applications in separate terminals:

```powershell
dotnet run --project src/TradingCoach.Api --launch-profile http
dotnet run --project src/TradingCoach.Web --launch-profile http
dotnet run --project src/TradingCoach.Worker
```

Local URLs:

- API: `http://localhost:5080`
- health: `http://localhost:5080/health`
- OpenAPI: `http://localhost:5080/openapi/v1.json`
- Web: `http://localhost:5081`

The Web API base URL is configured with `Api:BaseUrl` and can be overridden with `Api__BaseUrl`. The upload limit defaults to 20 MB and can be overridden with `Imports__MaximumFileSizeBytes`.

### Local market-data fixture

The provider and fixture are both off by default. For deterministic local chart testing, set `MarketData__SyntheticFixtureEnabled=true` for API and Worker, restart them, sign in, open `/settings/market-data`, and choose **Load synthetic fixture**. The fixture is clearly labeled `SYNTHETIC-NOT-MARKET-TRUTH`, covers NQ/ES/YM, contains a deterministic U6→Z6 volume-roll boundary, intentionally leaves one NQ minute open as a gap, and includes nine named ICT research patterns. Re-running it is safe. The patterns are synthetic examples, never claimed as historical market behavior.

To use Databento Historical instead, set `MarketData__Databento__Enabled=true` and supply `DATABENTO_API_KEY` through your environment or secret store. Never commit the key. Configuration, API examples, provider behavior, and the opt-in smoke-test gate are documented in [docs/databento.md](docs/databento.md).

Authenticated market-data commands are queued for the Worker:

```powershell
Invoke-RestMethod -Method Post -Uri "$api/api/market-data/catalog/sync" -Headers $headers
$request = @{
    symbol = "NQ"; from = "2026-08-17T00:00:00Z"; to = "2026-08-20T00:00:00Z"
    timeframe = "OneMinute"; contractSelection = "VolumeFrontMonth"
} | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri "$api/api/market-data/backfills" `
    -Headers $headers -ContentType "application/json" -Body $request
```

NQ, ES, and YM are the enabled products. The model supports 1s, 1m, 2m, 5m, 15m, 1h, 4h, 1d, and 1w; 1m is the canonical intraday store and 2m/5m/15m/1h/4h are derived. Open `/market-analysis` for contract-aware unadjusted candles and roll markers, or `/settings/market-data` for provider/catalog/coverage/ingestion/gap diagnostics and operational actions.

### Optional live market data

The coordinated Databento Raw pipeline is also off by default. Set `MarketData__Live__Enabled=true` for the Worker and supply `DATABENTO_API_KEY` through a secret store, then restart the Worker. Use **Market Analysis → Live** for finalized/partial candles and deterministic ICT context, and `/settings/market-data/live` for sessions, cursors, freshness, latency, throughput, recovery, and leader status. Full setup, behavior, API endpoints, replay semantics, and the opt-in provider smoke test are documented in [docs/live-market-data.md](docs/live-market-data.md).

### Run deterministic ICT analysis

Keep API, Web, and Worker running. Load market data, open `/market-analysis`, choose NQ, ES, or YM and a trading date, then select **Run ICT analysis**. The API queues a durable owner-scoped run and the Worker computes the result. The page polls status, loads feature overlays and scenarios, and reports stale output when a canonical source bar is revised. `/ict-models` explains each named static model.

PowerShell with the authenticated `$headers` from the authentication example:

```powershell
$body = @{
    symbol = "NQ"
    from = "2026-08-20T09:55:00Z"
    to = "2026-08-20T12:00:00Z"
    baseTimeframe = "OneMinute"
    configurationVersion = "ict-v1"
    forceRecalculate = $false
} | ConvertTo-Json
$run = Invoke-RestMethod -Method Post -Uri "$api/api/ict/analyses" `
    -Headers $headers -ContentType "application/json" -Body $body
Invoke-RestMethod -Uri "$api/api/ict/analyses/$($run.id)" -Headers $headers
```

ICT APIs:

```text
POST /api/ict/analyses
GET  /api/ict/analyses/{analysisId}
GET  /api/ict/analyses/{analysisId}/features
GET  /api/ict/features/{featureId}
GET  /api/ict/analyses/{analysisId}/scenarios
GET  /api/ict/analyses/{analysisId}/performance
GET  /api/ict/context?symbol=NQ&timestamp={utcTimestamp}
GET  /api/ict/models
```

`ict-v1` is the only supported configuration version. Its exact formulas, lifecycle behavior, replay/no-look-ahead guarantees, gap/roll treatment, configuration defaults, and limitations are in [docs/ict-engine.md](docs/ict-engine.md). Scenario scoring and named model rules are in [docs/ict-scenarios.md](docs/ict-scenarios.md).

In Development, API and Web data-protection keys are written under the ignored `.tools` directory so local bearer/refresh-token encryption does not depend on a machine profile directory. Production deployments should configure durable, access-controlled key storage.

## Authentication

The API uses ASP.NET Core Identity's password hasher, lockout support, bearer access tokens, and refresh tokens. Passwords require at least 10 characters plus upper case, lower case, a digit, and a non-alphanumeric character. Five failed attempts lock the user for 15 minutes.

Register:

```powershell
$api = "http://localhost:5080"
$credentials = @{
    email = "trader@example.test"
    password = "LocalOnly!42Secure"
} | ConvertTo-Json

Invoke-RestMethod -Method Post -Uri "$api/api/auth/register" -ContentType "application/json" -Body $credentials
```

Log in and keep the bearer token in the current PowerShell process:

```powershell
$tokens = Invoke-RestMethod -Method Post -Uri "$api/api/auth/login?useCookies=false&useSessionCookies=false" -ContentType "application/json" -Body $credentials
$headers = @{ Authorization = "Bearer $($tokens.accessToken)" }
Invoke-RestMethod -Uri "$api/api/auth/me" -Headers $headers
```

Refresh:

```powershell
$refreshBody = @{ refreshToken = $tokens.refreshToken } | ConvertTo-Json
$tokens = Invoke-RestMethod -Method Post -Uri "$api/api/auth/refresh" -ContentType "application/json" -Body $refreshBody
```

Log out:

```powershell
Invoke-RestMethod -Method Post -Uri "$api/api/auth/logout" -Headers $headers
```

The Blazor app stores access and refresh tokens in browser `sessionStorage`, never in query strings or persistent local storage. It automatically tries the refresh endpoint after an expired access token. Authentication-dependent rendering runs without prerendering so browser storage is available before protected components load.

## Create a trading account

`UserId` is never accepted from the client. It comes from the authenticated principal.

```powershell
$accountBody = @{
    name = "Tradovate Demo"
    broker = "Tradovate"
    externalAccountId = $null
    accountType = "Demo"
    startingBalance = 50000
    currency = "USD"
    isActive = $true
} | ConvertTo-Json

$account = Invoke-RestMethod -Method Post -Uri "$api/api/trading-accounts" -Headers $headers -ContentType "application/json" -Body $accountBody
```

## Import a Tradovate CSV

The upload endpoint is:

```text
POST /api/trading-accounts/{accountId}/imports/tradovate
Content-Type: multipart/form-data
file=<csv>
sourceTimeZoneId=America/New_York
```

With `curl.exe` from PowerShell:

```powershell
curl.exe -X POST "$api/api/trading-accounts/$($account.id)/imports/tradovate" `
  -H "Authorization: Bearer $($tokens.accessToken)" `
  -F "file=@C:\path\to\tradovate.csv;type=text/csv" `
  -F "sourceTimeZoneId=America/New_York"
```

The file must be non-empty, have a `.csv` extension, and fit the configured limit. Content is parsed as text only and is never executed or rendered as HTML.

Both one-execution-per-row exports and Tradovate matched-fill Performance exports are supported. Performance rows containing `buyFillId`, `sellFillId`, `buyPrice`, `sellPrice`, `boughtTimestamp`, and `soldTimestamp` are reconstructed into unique broker fills; repeated fill IDs have their matched quantities summed. Because that export omits commissions and fees, its imported costs are zero and execution-derived P&L is gross of those omitted costs.

### Expected semantic fields

Required:

- instrument/symbol
- side
- quantity
- price
- execution timestamp

Optional:

- contract symbol
- external execution ID
- external order ID
- commission
- fees
- account identifier (recognized but not used for ownership)

Supported normalized aliases are documented in [docs/tradovate-import.md](docs/tradovate-import.md). Header matching ignores case, whitespace, and punctuation. Multiple columns matching the same semantic field are rejected rather than guessed.

### Time zones

- offsets in CSV timestamps are respected and normalized to UTC
- `Z` timestamps remain UTC
- timestamps without an offset require `sourceTimeZoneId`
- `America/New_York` is the Web default and remains editable
- invalid time zones, daylight-saving gaps, and ambiguous fallback times are explicit row errors
- machine local time is never assumed

### Duplicate behavior

The raw file bytes are SHA-256 hashed. A file renamed without changing its bytes returns `409 Conflict` with `existingImportBatchId`; no second batch is created.

Each normalized execution also has a SHA-256 `SourceExecutionKey`. An external execution ID is preferred. Without one, the canonical account, source, contract/instrument, side, quantity, price, UTC time, commission, fees, and optional order ID are hashed. Repeated executions in different files are persisted as `Duplicate` row outcomes, counted as skipped, and do not create a second journal execution.

### Grouping rules

Executions are grouped independently by account plus contract symbol (or normalized root instrument when no contract is present), then ordered by UTC time, source row, and stable source key.

- flat to non-zero: new trade and `Entry`
- same-direction exposure increase: `ScaleIn`
- opposite fill that reduces but does not flatten: `ScaleOut`
- exact flatten: `Exit` and close the trade
- oversized opposite fill: split into an `Exit` fragment on the old trade and an `Entry` fragment on a new reversed trade

Both reversal fragments link to the same immutable imported execution. Quantity, commission, and fees are split proportionally without losing totals.

Existing open imported trades continue when later chronological fills arrive. An execution older than the latest grouped execution for the same account/contract is marked `Skipped` with `OUT_OF_ORDER_EXECUTION`; enriched historical trades are not rebuilt in this milestone.

## Import a Topstep CSV

Choose `Topstep` on the `/imports` page, or use:

```powershell
curl.exe -X POST "$api/api/trading-accounts/$($account.id)/imports/topstep" `
  -H "Authorization: Bearer $($tokens.accessToken)" `
  -F "file=@C:\path\to\trades_export.csv;type=text/csv" `
  -F "sourceTimeZoneId=America/New_York"
```

Topstep trade rows are converted into deterministic entry and exit executions. `Long` becomes buy then sell; `Short` becomes sell then buy. Exported fees and commissions are preserved on the exit execution, and authoritative P&L is recalculated from the fills. Full rules are in [docs/topstep-import.md](docs/topstep-import.md).

## Import history

```text
GET /api/trading-accounts/{accountId}/imports
GET /api/trading-accounts/{accountId}/imports/{batchId}
GET /api/trading-accounts/{accountId}/imports/{batchId}/rows?page=1&pageSize=50&status=Failed
```

Page size is bounded to 100. The upload response returns at most 25 error samples; the rows endpoint provides the complete paginated record.

## Trades

```text
GET /api/trades?tradingAccountId={id}&instrument=NQ&status=Closed&page=1&pageSize=25
GET /api/trades/{id}
```

Responses include average entry/exit price, entered/exited/open quantity, gross and net P&L, commission, fees, and execution count. The known USD value per index point is:

| Instrument | USD per point |
| --- | ---: |
| NQ | 20.00 |
| MNQ | 2.00 |
| ES | 50.00 |
| MES | 5.00 |
| YM | 5.00 |
| MYM | 0.50 |

Unknown instruments still group successfully, but gross and net P&L remain `null` and the import response includes a warning.

## Trade classification and corrections

The trade-details page separates read-only broker/execution facts from user-owned journal metadata. A trade begins `Unreviewed`, may move through `InReview` and `Reviewed`, and may be explicitly frozen. Frozen trades reject ordinary metadata and journal mutations until an owner supplies a reason to unfreeze them. Setup names are saved both as an owned `TradingSetupId` and a denormalized display value on the trade, so a later definition rename does not rewrite historical classification.

Every trade detail returns an opaque `concurrencyToken`. Classification, freeze, unfreeze, correction, and journal update/delete requests must send the token they loaded. Stale tokens return `409 Conflict` with Problem Details code `TRADE_CONCURRENCY_CONFLICT`; changes are never silently overwritten.

Classification endpoints:

```text
GET  /api/trades/{tradeId}/classification
PUT  /api/trades/{tradeId}/classification
POST /api/trades/{tradeId}/freeze
POST /api/trades/{tradeId}/unfreeze
POST /api/trades/{tradeId}/corrections
GET  /api/trades/{tradeId}/audit?page=1&pageSize=50
POST /api/trades/bulk-classification
PUT    /api/trades/{tradeId}/journal-entries/{entryId}
DELETE /api/trades/{tradeId}/journal-entries/{entryId}
```

User-owned catalogs expose create/list/get/update/archive/reactivate routes under `/api/trading-setups`, `/api/trading-mistakes`, and `/api/tags`. Archived definitions remain attached to historical trades but cannot be newly assigned. The Blazor catalog pages are `/settings/trading-setups` and `/settings/trading-mistakes`; `/trades` provides server-side classification filters and `/trades/{id}` provides the full workflow and audit timeline.

The correction endpoint accepts only instrument and contract display metadata plus a mandatory reason. It never accepts or changes direction, execution time/price/quantity, averages, P&L, commission, fees, or imported broker identifiers. An instrument change with an unknown or different futures point value is rejected because a future projection-reconciliation workflow is required.

## Weekly statistics

The `/weekly-reviews` page generates a deterministic review for an owned account, completed Monday-to-Sunday week, and selected IANA time zone. `America/New_York` is the UI default. Local Monday 00:00 is inclusive and the following local Monday 00:00 is exclusive; both boundaries are converted independently to UTC so daylight-saving transition weeks remain correct.

Realized-performance accounting includes only closed trades whose `ClosedAt` falls in that range and whose executions provide calculable realized gross and net P&L. A trade opened before the week and closed inside it is included. A trade opened inside the week but closed later belongs to its closing week. Open, cancelled, incomplete, foreign-account, and uncalculable trades are excluded.

Generate a review:

```powershell
$reviewRequest = @{
    weekStartDate = "2026-07-20"
    timeZoneId = "America/New_York"
    forceRecalculate = $false
} | ConvertTo-Json

$review = Invoke-RestMethod -Method Post `
  -Uri "$api/api/trading-accounts/$($account.id)/weekly-reviews" `
  -Headers $headers -ContentType "application/json" -Body $reviewRequest
```

Review APIs:

```text
POST /api/trading-accounts/{accountId}/weekly-reviews
GET  /api/trading-accounts/{accountId}/weekly-reviews?page=1&pageSize=25
GET  /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}
GET  /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/trades
GET  /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/breakdowns?dimension=Setup
GET  /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/equity-curve
GET  /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/findings
```

Rates are stored from 0 to 1 and formatted as percentages in the UI. Weekly `GrossProfit` is the sum of positive net trade results, `GrossLoss` is the absolute sum of negative net trade results, and `NetProfitLoss = GrossProfit - GrossLoss`. Expectancy is account currency per trade. Profit factor is null when there are no losses instead of using an artificial infinity. Missing R-multiples are excluded from R metrics.

The persisted equity curve starts at zero. Drawdown points are stored as zero or negative (`cumulative P&L - running peak`); the summary exposes maximum drawdown as a positive magnitude. Percentage drawdown remains null because the current model does not provide a reliable balance immediately before the first included trade.

Breakdowns are persisted for instrument, contract, setup, session, weekday, entry hour, exit hour, direction, plan adherence, and emotion. Setup whitespace and casing are normalized, with missing values grouped under `UNSPECIFIED`.

The statistics engine produces evidence-linked observations for setup performance, plan violations, session performance, negative-emotion expectancy, loss concentration, excessive losing same-day trade counts, and losing streaks. Configurable minimum samples and materiality thresholds avoid conclusions from tiny samples. These findings do not claim causation or statistical significance.

Each review stores `weekly-statistics-v1`, a SHA-256 hash of explicitly ordered snapshot inputs, immutable per-trade values, warnings, breakdowns, equity points, and finding references. An unchanged request returns the existing review. Changed inputs are calculated first, then calculation-owned children are replaced atomically; manual and future AI findings are preserved.

When an included source trade changes an input used by snapshots, breakdowns, statistics, or AI preparation, the calculated review is marked `IsStale` with a timestamp and safe reason. Its existing snapshot and AI history are retained and displayed as out of date. No background recalculation occurs. The existing generation endpoint recalculates only when the user explicitly requests it; success replaces calculation-owned children, changes the input hash when relevant, clears stale state, and supersedes the previous current AI analysis without deleting it.

## Weekly automation and notifications

Automation is disabled for existing and new users until explicitly enabled at `/settings/automation`. Select one or more active owned accounts, an IANA zone, weekday, and local time. Each account is scheduled independently for the previous completed Monday-to-Sunday week. `/settings/automation/history` shows orchestration state and safe retry, `/notifications` is the in-app inbox, and `/settings/ai-usage` shows user-scoped operational telemetry.

`TradingCoach.Worker` is required for scheduling and execution. Its scheduler polls every 60 seconds by default and catches up the most recent missed occurrence within seven days. A SHA-256 schedule key and database unique constraint prevent duplicate occurrences across restarts or Worker instances. Scheduled jobs use PostgreSQL `FOR UPDATE SKIP LOCKED`, bounded leases, expired-lease reclaim, exponential retry, and cancellation-aware loops.

The configured local time is authoritative. A DST gap advances minute-by-minute to the first valid local instant. A duplicated fall-back time uses the larger UTC offset, which is the earlier UTC occurrence. The resolved UTC instant is persisted. Server and browser local time are never used for schedule identity.

The Worker calls the existing deterministic weekly-review service. Current snapshots are reused and stale inputs are recalculated. Zero-trade weeks complete successfully without an AI call. AI-disabled, budget-limited, daily-limit, or permanent AI failure leaves statistics usable as `CompletedWithoutAi` with a controlled reason. Automatic AI uses the existing `AgentRun` queue and preserves its idempotency, privacy, prompt/schema, and evidence rules.

Safe default configuration is present in API and Worker `appsettings.json`:

```text
Automation:Scheduler:Enabled
Automation:Scheduler:PollIntervalSeconds
Automation:Scheduler:JobPollIntervalSeconds
Automation:Scheduler:LeaseDurationSeconds
Automation:Scheduler:CatchUpDays
Automation:Scheduler:MaxJobAttempts
Notifications:Email:Enabled
Notifications:Email:Provider          # Logging in development
Notifications:Email:FromAddress
Notifications:Email:FromName
Notifications:Email:MaxAttempts
```

In-app persistence is the authoritative notification record. The logging email provider logs only a masked recipient, controlled subject/type, and notification ID—never provider secrets or journal content. Email is disabled by default and is dispatched by a separate `DispatchNotification` job, so external delivery failure cannot roll back a successful weekly review.

The approved price catalog is static operator configuration; prices are never scraped:

```json
{
  "AiPricing": {
    "CatalogVersion": "unconfigured",
    "Models": {
      "gpt-5.6-terra": {
        "EffectiveFrom": null,
        "InputPerMillionUsd": null,
        "CachedInputPerMillionUsd": null,
        "OutputPerMillionUsd": null
      }
    }
  }
}
```

Replace `unconfigured` and null amounts only with reviewed rates for the exact deployed model. Missing or incomplete pricing produces no estimated cost and disables monetary enforcement; it never blocks deterministic statistics. The per-user daily automatic-analysis limit remains active without prices. Manual AI requests are not charged against that automatic-run limit.

Automation API:

```text
GET  /api/automation/weekly-review/settings
PUT  /api/automation/weekly-review/settings
GET  /api/automation/weekly-review/next-run
GET  /api/automation/weekly-review/history
GET  /api/automation/weekly-review/history/{runId}
POST /api/automation/weekly-review/history/{runId}/retry
GET  /api/automation/weekly-review/ai-usage?from=2026-08-01&to=2026-08-31

GET  /api/notifications
GET  /api/notifications/unread-count
POST /api/notifications/{id}/read
POST /api/notifications/read-all
```

All routes derive `UserId` from the bearer principal, bound page/range sizes, return `404` for foreign resources, accept only explicit payload contracts, and expose no arbitrary job creation/execution endpoint.

## Weekly AI review

AI interpretation is downstream of deterministic weekly statistics. The provider cannot modify trades, snapshots, metrics, or statistics-engine findings. Every insight and next-week priority must cite a source `TradeId` present in the persisted weekly snapshot, and the application validates those IDs before completing an analysis.

### Enable locally

OpenAI is disabled by default. Enable it for the API so owned users can queue work, but provide the secret only to the Worker process. In separate PowerShell terminals:

```powershell
# API terminal: no OpenAI secret
$env:OpenAI__Enabled = "true"
dotnet run --project src/TradingCoach.Api --launch-profile http

# Worker terminal: server-side secret only
$env:OpenAI__Enabled = "true"
$env:OpenAI__ApiKey = "<development secret>"
dotnet run --project src/TradingCoach.Worker

# Web terminal
dotnet run --project src/TradingCoach.Web --launch-profile http
```

Optional `OpenAI__ProjectId` and `OpenAI__OrganizationId` values also belong only in the Worker environment. Never place them in Blazor configuration. The configured model defaults to `gpt-5.6-terra`; production should prefer a tested pinned model snapshot when one is available. The model, reasoning effort, maximum output tokens, prompt/schema versions, polling, lease, retry limits, text bounds, and pricing are configuration-driven. `store=false` is enforced in code.

Cost remains `null` until model pricing is explicitly configured. For example, set `OpenAI__PricingVersion` and the three `OpenAI__Pricing__<model>__InputPerMillionUsd`, `CachedInputPerMillionUsd`, and `OutputPerMillionUsd` values from your approved pricing source; do not assume README values remain current.

### Preview and queue by API

```powershell
$aiOptions = @{
    includeTradeNotes = $true
    includeJournalExcerpts = $true
    includeSetupDescriptions = $false
    includeMistakeNotes = $true
    outputLanguage = "English" # or Bulgarian
    forceNewAnalysis = $false
} | ConvertTo-Json

$base = "$api/api/trading-accounts/$($account.id)/weekly-reviews/$($review.review.summary.id)"
$preview = Invoke-RestMethod -Method Post -Uri "$base/ai-input-preview" `
  -Headers $headers -ContentType "application/json" -Body $aiOptions
$queued = Invoke-RestMethod -Method Post -Uri "$base/ai-analyses" `
  -Headers $headers -ContentType "application/json" -Body $aiOptions
Invoke-RestMethod -Uri "$base/ai-analyses/$($queued.analysis.id)/status" -Headers $headers
```

The preview returns the exact bounded JSON, included/truncated counts, omitted fields, byte size, model and versions, and the AI/weekly hashes. It excludes Identity fields, secrets, bearer tokens, raw CSV, raw imported-row JSON, and external broker account identifiers.

Queue lifecycle endpoints:

```text
POST /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/ai-input-preview
POST /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/ai-analyses
GET  /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/ai-analyses?page=1&pageSize=25
GET  /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/ai-analyses/{analysisId}
GET  /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/ai-analyses/{analysisId}/status
POST /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/ai-analyses/{analysisId}/retry
POST /api/trading-accounts/{accountId}/weekly-reviews/{reviewId}/ai-analyses/{analysisId}/cancel
```

Equivalent completed input returns `200` without another provider call; new or active work returns `202`. A forced generation is explicit, preserves earlier output, and may vary. Pending jobs can be cancelled; only failed jobs can be retried. Transient failures use bounded exponential backoff with deterministic jitter, while permanent failures stop. The Blazor weekly-review details page provides confirmation, exact preview, bounded status polling without fake percentages, evidence-linked results, retry/cancel controls, metadata, and history.

The output uses strict `weekly-review-output-v1` JSON Schema with no additional properties. The application then validates enums, non-empty text, bounded collections, valid/unique evidence, ordered priorities, small-sample limits, repeated insights, market-entry signals, profit guarantees/targets, significance claims, prompt disclosure, and unsupported authoritative monetary claims. One same-run semantic repair is allowed; a second invalid result fails without creating findings.

## Authorization behavior

All account, trade, execution, journal-entry, and import endpoints require a bearer token. Queries are scoped inside the Application and persistence boundaries. Access to another user's resource returns `404 Not Found` so resource existence is not disclosed. Unauthenticated calls return `401 Unauthorized`.

## Build and test

```powershell
dotnet restore TradingCoach.sln
dotnet build TradingCoach.sln --configuration Release --no-restore
$env:DOCKER_API_VERSION = "1.43" # only for older Docker Engine versions
dotnet test TradingCoach.sln --configuration Release --no-build --no-restore
```

The suite contains 424 tests: 50 domain, 304 application/parser/calculation/provider-contract, and 70 real PostgreSQL/API integration tests. Integration tests use PostgreSQL Testcontainers, not EF Core InMemory. Normal tests use deterministic fakes and never call OpenAI or Databento.

An optional minimal live-provider smoke test is gated by both `OPENAI_API_KEY` and `OPENAI_LIVE_SMOKE_TEST=true`; see [docs/weekly-ai-review.md](docs/weekly-ai-review.md). It sends synthetic data only and is inert during ordinary test execution.

The Databento Raw smoke test is independently gated by `DATABENTO_API_KEY` and `DATABENTO_LIVE_SMOKE_TEST=true`; see [docs/live-market-data.md](docs/live-market-data.md). It is inert during ordinary test execution.

## Historical ICT AI market analyst

The `/market-analysis` workflow now combines the deterministic chart/context with an evidence-grounded historical AI interpretation for NQ, ES, and YM. Choose a trading date and New York as-of time, preview the exact bounded JSON, inspect data warnings, and then generate. Preview can prepare missing deterministic source runs and never contacts OpenAI. AI cards clearly separate exact deterministic scenario fields from interpretive prose; `NO TRADE` and `WAIT` are successful outcomes. Evidence chips link back to deterministic chart context, and owner-scoped history preserves hashes, model/prompt versions, decisions, cost, current, and stale state.

External generation is off by default and requires both:

```text
MarketAnalysis__Ai__Enabled=true
MarketAnalysis__Ai__MarketDataAiUseApproved=true
```

Only set the second value after the deployment owner confirms the active market-data license permits the intended external AI/non-display processing. Configure provider behavior with `OpenAI__MarketAnalysis__*`; supply the API key only to the Worker secret store. The official Responses API call uses strict JSON Schema, `store=false`, no tools/search, one optional semantic repair, and the existing durable `AgentRun`/cost telemetry.

Local verification uses the synthetic fixture and fake market-AI provider; automated tests never call OpenAI. Start PostgreSQL, apply migrations, run API/Web/Worker, load the synthetic NQ/ES/YM fixture, run or allow preview to prepare the three deterministic ICT contexts, then retry **Preview Exact Input**. Leave the two guards false unless explicitly exercising provider generation. Full input/output, validation, endpoint, and limitation details are in [docs/ict-ai-market-analysis.md](docs/ict-ai-market-analysis.md).

## Current limitations

- no safe historical projection rebuilding; out-of-order imported executions are skipped
- uploaded CSV files are not retained after parsing; normalized raw row JSON is retained
- Tradovate and Topstep are the only implemented broker CSV parsers
- no broker REST/WebSocket synchronization
- drawdown percentage is null until a trustworthy pre-week balance baseline exists
- development email delivery is logging-only; production needs an explicit provider implementation and deployment secrets
- a single current approved price per model is configured; historical provider price-table ingestion is intentionally absent
- live ingestion is limited to Databento Raw DBN v3 trades for coordinated NQ/ES/YM; there is no order-book feed, synthesized empty candle, alert, or automatic execution
- no hard cancellation of an already-running provider call from the UI; application shutdown cancellation is supported and an expired lease is recoverable
- AI cost is only an estimate and remains unavailable until pricing is explicitly configured
- no execution-projection reconciliation; financially significant instrument corrections are rejected

## Recommended next milestone

Add production-grade telemetry/retention policies and explicit operator controls for reconciliation, then consider opt-in analysis notifications. Keep market-data licensing approval explicit and keep notifications entirely separate from order execution.
