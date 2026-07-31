# TradingCoach

TradingCoach is a modular-monolith foundation for a futures trading journal. It stores logical trades and their broker executions, captures journaling context, and establishes traceable persistence for future weekly coaching and daily market-analysis agents.

## Current milestone

This milestone provides the production-oriented .NET 10 foundation: domain rules, application use cases, PostgreSQL persistence and migrations, a persistence-backed Web API, an independent Blazor shell, an idle Worker Service extension point, automated tests, and local Docker infrastructure.

It intentionally does not implement authentication, broker/CSV imports, file storage, AI providers or prompts, scheduling, market data, ICT calculations, signals, recommendations, billing, or order execution.

## Architecture

The repository is a modular monolith with dependencies pointing inward:

```text
Web/API/Worker -> Infrastructure -> Application -> Domain
          API -> Contracts
```

- `TradingCoach.Domain` owns entities, enums, invariants, and domain exceptions. It has no persistence or framework dependencies.
- `TradingCoach.Application` owns use-case services and narrow persistence/time abstractions.
- `TradingCoach.Infrastructure` implements those abstractions with EF Core and PostgreSQL.
- `TradingCoach.Contracts` owns transport-only request and response models; EF entities never cross the API boundary.
- `TradingCoach.Api` composes dependencies and exposes the initial journal endpoints, OpenAPI, Problem Details, and health checks.
- `TradingCoach.Web` is an independently hosted Blazor Web App shell.
- `TradingCoach.Worker` is a cleanly starting/stopping host for future scheduled work and performs no polling today.
- The three test projects cover domain rules, application behavior, and real PostgreSQL provider behavior.

See [docs/architecture.md](docs/architecture.md) for the detailed decisions.

## Prerequisites

- .NET SDK 10.0.302 or a compatible newer 10.0 patch SDK
- Docker Desktop or another Docker Engine with Compose v2
- PostgreSQL client tools are optional

## Start PostgreSQL

Copy `.env.example` to `.env` if you want to override the safe development defaults, then run:

```powershell
docker compose up -d postgres
docker compose ps
```

The default database is `tradingcoach_dev` on `localhost:5432`. The checked-in password is development-only and is not a production secret.

## Restore and migrate

```powershell
dotnet tool restore
dotnet restore TradingCoach.sln
dotnet ef database update --project src/TradingCoach.Infrastructure --startup-project src/TradingCoach.Infrastructure
```

Create a later migration with:

```powershell
dotnet ef migrations add MigrationName --project src/TradingCoach.Infrastructure --startup-project src/TradingCoach.Infrastructure --output-dir Persistence/Migrations
```

## Run applications

API:

```powershell
dotnet run --project src/TradingCoach.Api --launch-profile http
```

Blazor Web App:

```powershell
dotnet run --project src/TradingCoach.Web --launch-profile http
```

Worker:

```powershell
dotnet run --project src/TradingCoach.Worker
```

Local URLs:

- API: `http://localhost:5080`
- Health: `http://localhost:5080/health`
- OpenAPI document: `http://localhost:5080/openapi/v1.json`
- Web: `http://localhost:5081`

The Web API URL is configured through `Api:BaseUrl` in `src/TradingCoach.Web/appsettings.json` and can be overridden with `Api__BaseUrl`.

## API surface

```text
GET  /health
POST /api/trading-accounts
GET  /api/trading-accounts/{id}
GET  /api/trading-accounts?userId={id}
POST /api/trades
GET  /api/trades/{id}
GET  /api/trades?tradingAccountId={id}
POST /api/trades/{tradeId}/executions
POST /api/trades/{tradeId}/journal-entries
```

Authentication is deliberately deferred. Until it is added, the caller supplies `UserId`; this is suitable only for the current local foundation milestone.

## Build and test

```powershell
dotnet build TradingCoach.sln --configuration Release
dotnet test TradingCoach.sln --configuration Release --no-build
```

Integration tests use Testcontainers with PostgreSQL rather than EF Core InMemory. A running Docker engine is therefore required for `TradingCoach.IntegrationTests`.
If an older Docker engine rejects Testcontainers' default client API version, set the supported version before testing; for example, Docker Engine 24.0 uses `$env:DOCKER_API_VERSION = "1.43"`.

## Current limitations

- No authentication, authorization, or tenant enforcement
- No endpoint yet for tags, screenshots, imports, reviews, or agent-run administration
- No screenshot storage provider
- No broker ingestion or CSV parsing
- No AI or market-data integration
- No scheduled jobs or fake background work
- No calculated average entry/exit prices; executions remain the authoritative fills
- No production secrets or deployment manifests

## Next milestone

Add authenticated user ownership and the first broker-import workflow: upload metadata, idempotent import batches keyed by file hash, parser boundaries, execution normalization, and deterministic grouping of fills into logical trades. Keep AI and market analysis out of that milestone so imported journal data can be validated first.
