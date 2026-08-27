# ICT AI market analysis

TradingCoach's ICT AI market analyst is a historical/replay interpretation layer over persisted outputs from the deterministic `ict-v1` engine. It is not an ICT detector and does not calculate structure, liquidity, SMT, entry zones, invalidations, objectives, scenario state, or scenario score.

## Data flow and as-of boundary

The server resolves completed, non-stale NQ, ES, and YM ICT runs that all cover one explicit `AsOfUtc`. If a source is absent, preview queues the required deterministic runs and returns `ICT_CONTEXT_NOT_READY` until the Worker completes them. Browser-supplied analysis-run IDs are never trusted.

Only features detected by `AsOfUtc` are included. A confirmation after that timestamp is reconstructed as `Detected`; later mitigation and invalidation transitions are removed. Scenario state is reconstructed from evaluation and lifecycle timestamps. Only `Watching`, `Eligible`, and `Triggered` scenarios are supplied. Scenario outcomes, target-hit timestamps, MFE, and MAE are never included, even after they become known.

Each instrument receives the same effective timestamp and a bounded context containing its analytical contract, trading date/session, last canonical close, latest deterministic structures, prioritized feature evidence, candidate scenarios, factor states, objectives, and data-quality warnings. Cross-market input contains only already-detected SMT events, leader/non-confirming instruments, source feature IDs, HTF alignment, roll warnings, and gap warnings.

## Exact external AI input

The exact JSON returned by `POST /api/market-analysis/ai-input-preview` is the JSON later persisted and sent to the provider. It includes:

- the same `AsOfUtc` for NQ, ES, and YM;
- normalized feature IDs, type, instrument, timeframe, direction, timestamps, exact decimal prices/ranges, reconstructed as-of state, and source feature IDs;
- normalized scenario IDs, type, direction, reconstructed state, exact score, model, entry range, invalidation, ordered objectives, factors, and evidence IDs;
- compact cross-market SMT and data-completeness fields;
- source run IDs and versioned hashes in preview metadata.

Default limits are 120 features and 20 scenarios per instrument. Deterministic ordering and length-prefixed SHA-256 hashing make equivalent inputs stable.

The input does not include full one-minute history, raw DBN/CSV, raw Databento records or metadata, order-book data, provider instrument payloads, entity `EvidenceJson`, API keys, provider credentials, user free text, scenario outcomes, future invalidation/mitigation, target hits, MFE, or MAE. Version 1 sends no optional evidence bars to the external provider; evidence bar IDs remain available through deterministic feature APIs.

## Licensing and configuration guard

Exact local preview does not transmit data externally. Provider work is allowed only when both deployment-owner switches are true:

```text
MarketAnalysis__Ai__Enabled=true
MarketAnalysis__Ai__MarketDataAiUseApproved=true
```

The second switch is an explicit deployment-owner attestation that the active market-data license permits the intended external AI/non-display processing. TradingCoach does not infer legal entitlement. A disabled feature returns `MARKET_ANALYSIS_AI_DISABLED`; missing licensing approval returns `MARKET_DATA_AI_USE_NOT_APPROVED`. The API queue/retry paths and Worker processor enforce the guard independently.

Provider options live under `OpenAI:MarketAnalysis`. `store` is always false. The official Responses API adapter uses no web search, file search, tools, or browser calls. Model, reasoning effort, output-token bound, queue leases, retries, and the single semantic-repair allowance are configurable. Unknown pricing produces a null cost rather than a guess.

## Versioned prompt and output

Version 1 uses immutable embedded resources:

```text
PromptVersion: ict-market-analysis-v1
OutputSchemaVersion: ict-market-analysis-output-v1
```

Prompt and schema SHA-256 hashes are persisted with every analysis. The strict output requires one NQ, ES, and YM record, cross-market interpretation, bias, decision, optional deterministic draw on liquidity, optional primary/alternative scenarios, evidence IDs, missing confirmations, no-trade conditions, and structural/data warnings.

Bias (`bullish`, `bearish`, `neutral`, `mixed`, `insufficient_data`) is interpretive and never replaces deterministic timeframe structure. Decisions are `no_trade`, `wait_for_confirmation`, `candidate_long`, `candidate_short`, or `insufficient_data`.

`NO_TRADE` is a successful output. A candidate requires an exact supplied `Eligible` or `Triggered` scenario of the matching direction. `Watching` can only support waiting or no trade. Critical gap, roll ambiguity, or incomplete-session data prohibits candidate output.

## Evidence and numeric validation

Application semantic validation runs after JSON Schema validation. It rejects unknown/future/wrong-instrument feature IDs, unknown scenarios, cross-market SMT not present in input, contradictory primary/alternative selections, and Watching promotion. Scenario model, direction, state, score, entry low/high, invalidation, ordered objective prices, and objective feature IDs use exact decimal/ID comparison. A liquidity draw must match an active supplied liquidity feature's exact type and price.

The validator also rejects probabilities/win rates, guarantees, order execution, unsupported monetary P&L, statistical-significance claims, hidden-prompt disclosure, and future-outcome language. At most one repair is sent with the same authoritative input/schema and the validation errors. If repair remains invalid, both analysis and `AgentRun` fail safely; invalid output is not persisted as completed.

## Persistence, history, and staleness

`IctMarketAiAnalysis` owns the versioned input/output, hashes, language, decisions, status, usage linkage, history, and staleness metadata. `IctMarketAiAnalysisIctRun` normalizes its three source-run links and captures each source market-data/ICT hash. `AgentRun` with `AgentType=DailyMarketAnalysis` provides durable claim leases, bounded retry, request IDs, usage, cost, and error categories.

Equivalent current input reuses pending/running/completed work. `forceNewAnalysis` creates another generation without deleting history. Bar revision, source ICT staleness, or overlapping source recalculation marks dependent AI analyses stale and non-current. Old analyses remain readable for research.

All history is owner-scoped. Canonical market data can be shared, but user A cannot read, retry, cancel, or inspect user B's AI analysis.

## API and local workflow

```text
POST /api/market-analysis/ai-input-preview
POST /api/market-analysis/ai-analyses
GET  /api/market-analysis/ai-analyses
GET  /api/market-analysis/ai-analyses/{id}
GET  /api/market-analysis/ai-analyses/{id}/status
GET  /api/market-analysis/ai-analyses/{id}/evidence
POST /api/market-analysis/ai-analyses/{id}/retry
POST /api/market-analysis/ai-analyses/{id}/cancel
```

In `/market-analysis`, choose the historical trading date, New York as-of time, and language. The 09:30/10:00/11:00/12:00 buttons only select timestamps. Preview first; the initial preview may queue missing deterministic NQ/ES/YM contexts. Retry preview after the Worker completes them. Review warnings and exact JSON, then generate only after the deployment guards are enabled. Completed cards separate deterministic scenario fields from AI prose and expose evidence links back to the chart. History preserves model, prompt, decisions, hash, cost, current, and stale state.

This milestone has no live feed, daily scheduler, alerts, news/tools, screenshot analysis, broker execution, or autonomous trading.
