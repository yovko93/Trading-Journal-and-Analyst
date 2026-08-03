# Trade classification and historical corrections

## Integrity boundary

The classification workflow edits journal metadata, not broker truth. Editable fields are setup, session, higher-timeframe bias, plan adherence, planned risk, initial stop, planned target, trade/classification notes, tags, mistake assignments, review state, and journal entries. Imported rows and generated execution facts have no arbitrary edit endpoint. Direction, open/close timestamps, execution prices/quantities, averages, P&L, commission, fees, execution count, external IDs, hashes, file data, and raw import data are non-editable here.

Instrument and contract display values use the explicit correction endpoint. The user must provide a reason and unfreeze the trade first. A root change is accepted only when the known USD-per-point specification is unchanged; unknown or financially different roots return a validation error stating that projection reconciliation is required. Imported executions are never changed.

## Review lifecycle

```text
Unreviewed -> InReview -> Reviewed -> Frozen
Unreviewed -------------> Reviewed
Reviewed -> InReview
Frozen --explicit unfreeze + reason--> Reviewed
```

Only `Reviewed` may freeze. Ordinary updates cannot request `Frozen`. A 10–500 character reason is mandatory to unfreeze. Current `FrozenAt` is cleared on unfreeze; immutable `TradeFrozen` and `TradeUnfrozen` audit rows retain the historical timestamps and reason.

## Setups, mistakes, and tags

Definitions belong to the authenticated user. Names are trimmed and uniquely normalized per user, so `Breakout` and ` breakout ` conflict for one user while another user may use the same name. Archive/reactivate replaces hard deletion. Archived definitions remain on historical trades but are unavailable for new assignments.

Trades store `TradingSetupId` plus `SetupName`. The latter is a denormalized historical display snapshot and does not change when a setup is renamed. `TradeMistake` uses the trade/definition composite key and stores assignment severity and optional notes. `TradeTag` also uses a composite key. Cross-user IDs return `404`.

## Concurrency and freeze examples

Load classification, retain `concurrencyToken`, and send it on mutation:

```http
PUT /api/trades/{id}/classification
Content-Type: application/json

{
  "session": "NewYorkAm",
  "higherTimeframeBias": "Bullish",
  "followedTradingPlan": true,
  "reviewStatus": "InReview",
  "tagIds": [],
  "mistakes": [],
  "expectedConcurrencyToken": "opaque-token"
}
```

A stale/missing token is never ignored. A stale token returns `409` Problem Details with `code: TRADE_CONCURRENCY_CONFLICT`. Reload and intentionally reapply the edit. Freeze and unfreeze requests use the same token contract.

## Audit and journal behavior

Every successful mutation appends a controlled `TradeChangeAudit` in the same transaction. Audit JSON contains only changed field names and relevant safe before/after values; identical updates create no audit row. Correction and unfreeze reasons are retained. The API never exposes another user's history.

Journal update/delete routes validate through the owning trade and concurrency token. Delete is soft: `IsDeleted`/`DeletedAt` retain the row, while trade details, weekly emotion/confidence/discipline aggregation, note excerpts, and future input ignore it. Add/update/delete create audit rows and invalidate an affected calculated review.

## Weekly stale example

If a snapshotted trade changes setup, session, bias, plan flag, planned risk, tags, mistakes, included notes, or selected journal values, the review is marked out of date. The existing historical snapshot remains visible. No scheduler runs. Explicit generation/recalculation rebuilds calculation children, updates the hash, and clears stale state only on success.

## Bulk behavior

`POST /api/trades/bulk-classification` accepts at most 50 explicit trade ID/token pairs. Safe operations are setup/session/bias/plan assignment, tag attachment, and transition to `InReview` or `Reviewed`. Each item is its own transaction and audit boundary; the response reports success, validation, not-found, or concurrency conflict per item. Stop/target/risk, free text, individual mistake notes, frozen trades, and broker facts are excluded.

## UI

- `/settings/trading-setups`: create, edit, archive/reactivate, and usage counts
- `/settings/trading-mistakes`: create, edit, category/severity, archive/reactivate, and usage counts
- `/settings/tags`: create, edit, archive/reactivate, and usage counts
- `/trades`: bounded server-side account/instrument/setup/session/review/plan/mistake/tag/date filters
- `/trades/{id}`: classification, tags, mistakes, journal, freeze/unfreeze, correction, audit, immutable executions, and stale-review warning
- `/weekly-reviews`: current/stale state and explicit recalculation

## Limitations

There is no execution editing, imported-row mutation, projection rebuilding, automatic recalculation, AI call, setup-code execution, strategy detection, broker sync, market data, or scheduled job. The Worker remains idle.
