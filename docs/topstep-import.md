# Topstep CSV import

## Endpoint and UI

Select `Topstep` on the authenticated `/imports` page, or call:

```http
POST /api/trading-accounts/{accountId}/imports/topstep
Authorization: Bearer <access-token>
Content-Type: multipart/form-data
```

The form accepts `file` and `sourceTimeZoneId`. Topstep timestamps normally include an explicit offset, which takes precedence over the selected source time zone.

## Expected export

The supported Topstep trade export contains:

```text
Id, ContractName, EnteredAt, ExitedAt, EntryPrice, ExitPrice,
Fees, PnL, Size, Type, Commissions
```

`TradeDay` and `TradeDuration` may also be present and are retained in raw audit JSON. Headers are normalized for case, whitespace, and punctuation. Missing required fields produce a Topstep-specific fatal parse error.

## Execution reconstruction

Each source row is normalized into two immutable broker executions:

- `Long`: buy at `EnteredAt`, sell at `ExitedAt`
- `Short`: sell at `EnteredAt`, buy at `ExitedAt`

Execution IDs are derived as `{Id}:entry` and `{Id}:exit`, while the Topstep trade ID is retained as the external order ID. Entry and exit quantities both use `Size`. The exact contract is preserved and the root instrument is normalized.

All row-level `Fees` and `Commissions` are assigned to the synthesized exit execution. This preserves the exact total without introducing half-cent rounding. Topstep `PnL` is treated as gross validation/audit data; authoritative gross P&L is recalculated from prices, direction, quantity, and the futures point-value table. Net P&L subtracts both fees and commissions.

The normal signed-position grouping engine then projects chronological executions into logical trades. Concurrent or overlapping Topstep rows for the same contract may therefore become scale-in/scale-out activity in one logical trade instead of one application trade per CSV row.

## Validation and duplicate behavior

- IDs and contracts are required.
- `Type` must be `Long` or `Short`.
- size and prices must be positive decimals.
- fees and commissions must be non-negative decimals.
- exit time cannot precede entry time.
- explicit offsets are converted to UTC; naive times require `sourceTimeZoneId`.
- file duplicates and execution duplicates are scoped to `ImportSource.TopstepCsv`, independently from Tradovate imports.
- failed parse batches do not prevent retrying the corrected or newly supported file.

The original file is not retained. Every normalized execution retains the source row as JSON for auditability.
