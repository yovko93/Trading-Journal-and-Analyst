# TradingCoach

TradingCoach is a .NET 10 modular monolith for an authenticated futures trading journal. It imports Tradovate execution CSV files into immutable broker facts, detects duplicate files and executions, and deterministically projects fills into logical trades with calculated futures P&L.

## Current milestone

Implemented:

- ASP.NET Core Identity with `Guid` users and roles
- Identity bearer access and refresh tokens for the separate Blazor Web app
- authenticated ownership of trading accounts, trades, executions, journal entries, and imports
- Tradovate CSV upload, validation, SHA-256 file hashing, and row-level audit history
- database-backed execution idempotency
- signed-position grouping with scale-in, scale-out, close, and reversal splitting
- point-value P&L for NQ, MNQ, ES, MES, YM, and MYM
- interactive Blazor registration, login, logout, accounts, imports, import rows, trades, and trade details
- PostgreSQL migrations and 85 automated tests, including real PostgreSQL Testcontainers tests

AI, market data, charting, broker APIs, scheduled jobs, and automatic execution remain intentionally out of scope.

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

See [docs/architecture.md](docs/architecture.md) and [docs/tradovate-import.md](docs/tradovate-import.md).

## Prerequisites

- .NET SDK 10.0.302 or a compatible newer .NET 10 SDK
- Docker Desktop or another Docker Engine with Compose v2

## Local setup

Start PostgreSQL:

```powershell
docker compose up -d postgres
docker compose ps
```

Restore and apply both migrations:

```powershell
dotnet tool restore
dotnet restore TradingCoach.sln
dotnet ef database update --project src/TradingCoach.Infrastructure --startup-project src/TradingCoach.Infrastructure
```

The migrations are:

1. `InitialTradingJournalSchema`
2. `AddIdentityAndBrokerImportWorkflow`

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

## Authorization behavior

All account, trade, execution, journal-entry, and import endpoints require a bearer token. Queries are scoped inside the Application and persistence boundaries. Access to another user's resource returns `404 Not Found` so resource existence is not disclosed. Unauthenticated calls return `401 Unauthorized`.

## Build and test

```powershell
dotnet restore TradingCoach.sln
dotnet build TradingCoach.sln --configuration Release --no-restore
$env:DOCKER_API_VERSION = "1.43" # only for older Docker Engine versions
dotnet test TradingCoach.sln --configuration Release --no-build --no-restore
```

The current suite contains 85 tests: 11 domain, 48 application/parser/calculation, and 26 real PostgreSQL/API integration tests. Integration tests use PostgreSQL Testcontainers, not EF Core InMemory.

## Current limitations

- no safe historical projection rebuilding; out-of-order imported executions are skipped
- uploaded CSV files are not retained after parsing; normalized raw row JSON is retained
- only the Tradovate CSV parser is implemented
- no broker REST/WebSocket synchronization
- no charts, screenshots UI, AI, market data, scheduled jobs, billing, or automatic execution

## Recommended next milestone

Add safe, user-confirmed historical projection rebuilding plus import preview/mapping for additional Tradovate export variants. Keep broker synchronization and AI separate until import correction and reconciliation workflows are proven.
