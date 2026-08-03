# Tradovate CSV import

## Endpoint

```http
POST /api/trading-accounts/{accountId}/imports/tradovate
Authorization: Bearer <access-token>
Content-Type: multipart/form-data
```

Form fields:

- `file`: required non-empty `.csv`, maximum 20 MB by default
- `sourceTimeZoneId`: used for execution timestamps without a UTC offset; the Web default is `America/New_York`

The account must belong to the authenticated user. The upload is parsed synchronously for this milestone. The original file is not retained.

## Header normalization and aliases

Headers are lower-cased and stripped of whitespace and punctuation before matching. For example, `Buy / Sell`, `buy-sell`, and `BUYSELL` normalize to the same header. Matching is exact after normalization; arbitrary fuzzy matching is not used.

| Semantic field | Required | Accepted normalized aliases |
| --- | --- | --- |
| Instrument | yes | `instrument`, `symbol`, `product`, `productcode`, `root`, `rootsymbol` |
| Contract symbol | no | `contract`, `contractsymbol`, `contractname`, `fullsymbol` |
| Side | yes | `side`, `buysell`, `action`, `direction` |
| Quantity | yes | `quantity`, `qty`, `filledqty`, `fillquantity`, `size` |
| Price | yes | `price`, `fillprice`, `executionprice`, `avgprice` |
| Timestamp | yes | `timestamp`, `executedat`, `executiontime`, `filltime`, `time`, `dateandtime` |
| Execution ID | no | `executionid`, `execid`, `fillexecutionid`, `fillid` |
| Order ID | no | `orderid`, `externalorderid`, `ordernumber` |
| Commission | no | `commission`, `commissions`, `brokercommission` |
| Fees | no | `fees`, `fee`, `exchangefees`, `clearingfees` |
| Account | no | `account`, `accountid`, `accountname` |

The account column is recognized for compatibility but never controls application ownership. Ownership always comes from the bearer user and route account ID.

If two columns match one semantic field, parsing stops with a conflict error. The importer does not guess which value is authoritative.

## Tradovate Performance export

The importer also recognizes Tradovate's matched-fill Performance export, whose rows contain both sides of a realized match:

```text
symbol, buyFillId, sellFillId, qty, buyPrice, sellPrice, boughtTimestamp, soldTimestamp
```

This is not treated as a one-execution-per-row document. A broker fill can occur in several matched rows when one fill is allocated across multiple opposing fills. The parser groups by `buyFillId` and `sellFillId`, verifies that repeated IDs keep the same symbol, side, price, and timestamp, and sums their matched quantities into one immutable execution. Buy and sell timestamps determine chronological position direction, so both long and short trades are reconstructed.

Performance timestamps have no offset in the standard export, so the selected `sourceTimeZoneId` is required. Commission and fee columns are not present in this format and therefore import as zero; the exported `pnl` value is retained in audit JSON but authoritative trade P&L is recalculated from normalized fills. Use an execution export when commission-accurate net P&L is required.

## Example fixture

The automated test fixture is at `tests/TradingCoach.Application.Tests/Fixtures/Tradovate/standard-executions.csv`:

```csv
Instrument,Contract Symbol,Buy/Sell,Qty,Fill Price,Execution Time,Execution ID,Order ID,Commission,Fees
NQ,NQU6,Buy,1,20000.25,2026-07-31T09:30:00-04:00,exec-1001,order-501,1.25,0.35
NQ,NQU6,Sell,1,20005.50,2026-07-31T09:31:00-04:00,exec-1002,order-502,1.25,0.35
```

Additional tests cover case differences, punctuation, every alias category, matched-fill Performance exports, repeated fill aggregation, malformed data, DST behavior, optional costs, and mixed valid/invalid rows.

## Row normalization

### Side

- `Buy`, `B`, and `Long` → `Buy`
- `Sell`, `S`, and `Short` → `Sell`
- any other value → `INVALID_SIDE`

### Numeric values

Invariant culture and decimal arithmetic are used. Standard unambiguous thousands separators are accepted by invariant numeric parsing.

- price and quantity must be greater than zero
- commission and fees must be zero or greater
- empty commission and fees default to zero
- `double` and `float` are not used

### Instrument and contract

The normalized root and exact contract are both preserved. Known initial roots include NQ, MNQ, ES, MES, YM, and MYM. A conventional month-code contract such as `RTYU6` is preserved as the contract while its root becomes `RTY`. Unknown roots are accepted.

### Timestamp

All persisted execution times are UTC `DateTimeOffset` values.

1. A value ending in `Z` remains UTC.
2. A numeric offset is respected and converted to UTC.
3. A naive timestamp uses `sourceTimeZoneId`.
4. A naive timestamp without a zone gets `SOURCE_TIME_ZONE_REQUIRED`.
5. An unknown zone gets `INVALID_SOURCE_TIME_ZONE`.
6. A daylight-saving gap gets `INVALID_DST_TIMESTAMP`.
7. An ambiguous fallback time gets `AMBIGUOUS_DST_TIMESTAMP`; the CSV must include an explicit offset.

Server local time is never used as a fallback.

## Row errors and audit data

A validation error affects only its row. Valid rows continue through duplicate detection and grouping. Each valid normalized source row becomes an immutable `ImportedExecution`; invalid rows become `ImportRowError` records. Both retain raw row data as JSON for inspection, but raw values are not rendered as HTML or executed.

Typical error codes include:

- `INSTRUMENT_REQUIRED`
- `INVALID_SIDE`
- `INVALID_QUANTITY`
- `INVALID_PRICE`
- `INVALID_COMMISSION`
- `INVALID_FEES`
- `INVALID_TIMESTAMP`
- `SOURCE_TIME_ZONE_REQUIRED`
- `INVALID_SOURCE_TIME_ZONE`
- `INVALID_DST_TIMESTAMP`
- `AMBIGUOUS_DST_TIMESTAMP`
- `MALFORMED_CSV_ROW`
- `DUPLICATE_EXECUTION`
- `OUT_OF_ORDER_EXECUTION`

The upload response contains at most 25 errors. Use the paginated rows endpoint for the complete set:

```text
GET /api/trading-accounts/{accountId}/imports/{batchId}/rows?page=1&pageSize=50&status=Failed
```

## File duplicate example

Uploading `fills.csv` and then renaming the same bytes to `july-fills.csv` produces the same SHA-256 file hash. The second request returns:

```http
HTTP/1.1 409 Conflict
Content-Type: application/problem+json
```

The Problem Details payload includes `existingImportBatchId`. No second batch is created.

## Execution duplicate examples

When `ExternalExecutionId` is present, account + source + external ID form the canonical input to the SHA-256 source key. A changed CSV containing the same ID is marked `Duplicate` even when its filename and raw bytes differ.

Without an external ID, these normalized fields form the key:

```text
TradingAccountId | TradovateCsv | ContractSymbol-or-Instrument | Side |
Quantity | Price | ExecutedAtUtc | Commission | Fees | ExternalOrderId-or-empty
```

Equivalent decimal representations such as `2`, `2.0`, and `2.0000` produce the same canonical value. Database uniqueness persists across API restarts and DbContext instances.

## Grouping examples

### Scale and close

```text
Buy 1  -> Entry, position +1
Buy 2  -> ScaleIn, position +3
Sell 1 -> ScaleOut, position +2
Sell 2 -> Exit, position 0, trade closed
```

### Short trade

```text
Sell 2 -> Entry, position -2
Buy 1  -> ScaleOut, position -1
Buy 1  -> Exit, position 0, trade closed
```

### Reversal

```text
Current position: +2 NQ
Imported fill: Sell 5 NQ

Generated projection:
1. Sell 2 Exit on the long trade
2. Sell 3 Entry on a new short trade
```

The immutable broker row remains quantity 5. Both generated fragments reference it. Commission and fees split 2/5 and 3/5 so their totals still equal the broker row.

## P&L

Weighted entry/exit prices and quantities are derived from executions. Realized P&L follows chronological average-open-cost accounting. Supported USD point values:

- NQ: 20
- MNQ: 2
- ES: 50
- MES: 5
- YM: 5
- MYM: 0.50

Unknown roots group normally but receive `null` gross and net P&L plus an import warning.

## Known limitations

- An execution earlier than the latest already-grouped execution for an open account/contract is skipped with `OUT_OF_ORDER_EXECUTION`.
- Existing enriched historical trades are not automatically destroyed and rebuilt.
- Uploaded source files are not retained after parsing.
- Only Tradovate CSV is implemented; no broker API or synchronization is present.
- CSV formula-looking values are treated only as strings; nothing in a row is executed.
