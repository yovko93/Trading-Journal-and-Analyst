# TradingCoach

TradingCoach is a .NET 10 modular monolith for an authenticated futures trading journal. It imports Tradovate and Topstep CSV files into immutable broker facts, deterministically projects fills into logical trades, and creates reproducible weekly realized-performance snapshots with objective statistics-based findings.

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
- PostgreSQL migrations and automated tests, including real PostgreSQL Testcontainers tests

AI, market data, broker APIs, scheduled jobs, and automatic execution remain intentionally out of scope.

## Architecture

Dependencies point inward:

```text
Web/API/Worker -> Infrastructure -> Application -> Domain
          API -> Contracts
```

- `TradingCoach.Domain`: entities, enums, and invariants
- `TradingCoach.Application`: use cases, ownership boundary, parser/grouping ports, deterministic grouping, and calculations
- `TradingCoach.Infrastructure`: EF Core/PostgreSQL, Identity stores, CsvHelper parser, symbol normalization, and contract specifications
- `TradingCoach.Contracts`: transport-only API request and response models
- `TradingCoach.Api`: bearer authentication, authorization, upload limits, Problem Details, health, and HTTP endpoints
- `TradingCoach.Web`: separate interactive Blazor server app that calls the API
- `TradingCoach.Worker`: idle extension host; no scheduled work runs in this milestone

See [docs/architecture.md](docs/architecture.md), [docs/tradovate-import.md](docs/tradovate-import.md), [docs/topstep-import.md](docs/topstep-import.md), and [docs/weekly-statistics.md](docs/weekly-statistics.md).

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

## Authorization behavior

All account, trade, execution, journal-entry, and import endpoints require a bearer token. Queries are scoped inside the Application and persistence boundaries. Access to another user's resource returns `404 Not Found` so resource existence is not disclosed. Unauthenticated calls return `401 Unauthorized`.

## Build and test

```powershell
dotnet restore TradingCoach.sln
dotnet build TradingCoach.sln --configuration Release --no-restore
$env:DOCKER_API_VERSION = "1.43" # only for older Docker Engine versions
dotnet test TradingCoach.sln --configuration Release --no-build --no-restore
```

The suite contains 137 tests: 11 domain, 91 application/parser/calculation, and 35 real PostgreSQL/API integration tests. Integration tests use PostgreSQL Testcontainers, not EF Core InMemory.

## Current limitations

- no safe historical projection rebuilding; out-of-order imported executions are skipped
- uploaded CSV files are not retained after parsing; normalized raw row JSON is retained
- only the Tradovate CSV parser is implemented
- no broker REST/WebSocket synchronization
- weekly reviews must be generated manually; there is no scheduler or background queue
- drawdown percentage is null until a trustworthy pre-week balance baseline exists
- no screenshots UI, AI, market data, scheduled jobs, billing, or automatic execution

## Recommended next milestone

Add editable trade classification and a review-freeze/correction workflow, then introduce an AI interpretation adapter that consumes only `WeeklyReviewAiInput`. Keep authoritative metrics in the deterministic engine and require every AI theme to cite persisted snapshot trade IDs.
