# Databento adapters

Databento provides the historical HTTP adapter behind `IHistoricalMarketDataProvider` and the optional coordinated Raw TCP live adapter behind `ILiveRawMarketDataClient`. Both are isolated in Infrastructure and disabled by default. The rest of TradingCoach consumes provider-neutral definitions, events, and canonical bars.

## Configuration

Use environment variables or a secret store; do not commit an API key:

```powershell
$env:MarketData__Databento__Enabled = "true"
$env:DATABENTO_API_KEY = "<your-key>"
$env:MarketData__Databento__Dataset = "GLBX.MDP3"
```

Restart API and Worker after changing configuration. Relevant defaults are shown in `.env.example` and both appsettings files:

- provider disabled
- `GLBX.MDP3` dataset
- `https://hist.databento.com` base URL
- 60-second timeout
- 3 bounded retries
- 31-day request range limit
- 100,000 provider-bar limit
- 2 intended concurrent provider requests
- no automatic 1m retention deletion

The API key is read from `MarketData:Databento:ApiKey` or `DATABENTO_API_KEY`, is used only to build the HTTP Authorization header, and is never returned by diagnostics, persisted, or logged.

## HTTP mapping

The adapter posts form data to `/v0/timeseries.get_range`, authenticates with HTTP Basic (API key as username and an empty password), and requests JSON Lines for streaming parsing. It maps:

- `definition` to instrument definitions and effective-dated provider identities
- `ohlcv-1s`, `ohlcv-1m`, and `ohlcv-1d` to canonical provider bar records
- `parent` symbology for catalog roots
- `raw_symbol` for dated contracts
- `continuous` for `ROOT.c.0`, `ROOT.v.0`, and `ROOT.n.0`

Databento-specific field names and numeric/text compatibility parsing are contained in one parser. Malformed lines fail with a stable safe provider error rather than leaking the response body.

Official references:

- [Historical HTTP authentication](https://databento.com/docs/api-reference-historical/basics/authentication?historical=http&live=http)
- [Historical timeseries range endpoint](https://databento.com/docs/api-reference-historical/timeseries/timeseries-get-range?historical=http&live=http)
- [OHLCV schemas](https://databento.com/docs/schemas-and-data-formats/ohlcv)
- [Symbology](https://databento.com/docs/standards-and-conventions/symbology)
- [Parent symbology example](https://databento.com/docs/examples/symbology/parent-symbology)

## Failure and retry behavior

Cancellation and request timeouts flow through the streaming response. HTTP 408, 429, and 5xx plus transient transport failures are retried with bounded exponential backoff, deterministic jitter, and `Retry-After` when supplied. Authentication/authorization, malformed data, unsupported schema/symbology, and other permanent responses fail without retry. User-facing failures contain only stable codes and safe summaries.

Catalog synchronization ignores spreads/options and accepts outright futures for the NQ/ES/YM roots. A changed definition updates the canonical contract and closes/creates an effective provider-identity interval. Backfill rejects returned bars that cannot be attached to a known matching dated contract.

When historical access is disabled, catalog/backfill/repair requests fail with `MARKET_DATA_PROVIDER_DISABLED`; canonical products, already stored bars, replay, diagnostics, and the synthetic fixture remain available. Live ingestion has a separate `MarketData:Live:Enabled` switch and Raw configuration. See [live-market-data.md](live-market-data.md) for authentication, DBN v3 scope, replay recovery, diagnostics, security, and its independently gated smoke test.

## Tests and optional live smoke test

The default automated tests use a mocked HTTP handler and verify endpoint, form parameters, Basic authentication shape without exposing a key, definition/bar/continuous parsing, retries, authentication failure, malformed JSONL, and cancellation. They do not make a paid network request.

The real historical smoke test is opt-in and bounded:

```powershell
$env:DATABENTO_API_KEY = "<your-key>"
$env:DATABENTO_HISTORICAL_SMOKE_TEST = "true"
dotnet test tests/TradingCoach.Application.Tests/TradingCoach.Application.Tests.csproj `
  --filter FullyQualifiedName~OptionalLiveHistoricalSmokeTest
```

It remains skipped unless both variables are present. Provider access, dataset entitlement, symbols, dates, response size, and charges depend on the Databento account; review their current product documentation and pricing before enabling it.
