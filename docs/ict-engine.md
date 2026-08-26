# Deterministic ICT engine

TradingCoach ICT rule set v1 (`ict-v1`) is an explainable historical-research engine for NQ, ES, and YM. It is deterministic code: no LLM, heuristic text interpretation, broker action, or future bar is used to create a feature. The names describe the rules implemented by TradingCoach; they are not a claim that every trader uses the same ICT definition.

## Inputs, timeframes, and versions

Canonical persisted one-minute OHLCV is the input. The engine uses the volume-roll continuous contract resolver and derives 5m, 15m, 1h, 4h, CME trading-day, and trading-week bars without price adjustment. A detector never spans a contract change or a known gap where that would fabricate continuity. New York analytical clocks use `America/New_York`, so DST is resolved by the same calendar boundary used by market data.

Every feature stores `AlgorithmCode` and `AlgorithmVersion`; the run stores `ConfigurationVersion`. `ict-v1` defaults are:

| Parameter | Value |
| --- | ---: |
| Swing left/right bars | 2 / 2 |
| Wilder ATR period | 14 |
| Displacement body/range ATR multiple | 1.0 / 1.2 |
| Bullish/bearish close-location threshold | at least 0.70 / at most 0.30 |
| Equal-liquidity tolerance | 2 ticks |
| Sweep excursion / confirmation | 1 tick / 1 following bar |
| Minimum FVG | 1 tick |
| IFVG close-through buffer | 0 ticks |
| Order-block lookback | 8 bars |
| SMT time tolerance | 5 minutes |
| Reference-open tolerance | 1 minute |
| Equilibrium half-width | 1% of range |
| OTE band/reference | 0.62–0.79 / 0.705 |
| Minimum eligible scenario score | 8 |
| Outcome expiry | 24 bars |

Changing effective bars, revisions, roll/gap flags, requested bounds, timeframe, configuration, calendars, sessions, or parameters changes the analysis input hash. The market-data hash covers ordered bar identity, contract identity, OHLCV, quality, provider revision timestamp, roll/gap flags, and aggregation evidence. Identical non-stale input for the same owner returns the existing completed run unless `forceRecalculate=true`.

## Exact v1 definitions

### ATR

True range is `max(high-low, abs(high-previousClose), abs(low-previousClose))`. The first ATR is the arithmetic mean of the first 14 true ranges. Later values use Wilder smoothing: `(previousAtr * 13 + currentTrueRange) / 14`. A contract roll resets the seed and requires a new full period.

### Confirmed swing

A swing high is strictly higher than the highs of two closed bars on both sides. A swing low is strictly lower than the lows of two closed bars on both sides. Equal neighbors do not qualify. Detection time is the pivot close, but confirmation time is the close of the second right-hand bar; the feature is unavailable before confirmation. A window containing a gap or more than one contract is rejected.

### Reference levels and sessions

The engine emits previous CME trading-day/week OHLC references, completed analytical session highs/lows, midnight, 09:30 and 10:00 New York opens, daily 18:00 New York open, and Monday weekly open. A previous range or completed session with missing/incomplete bars is suppressed with a warning. Reference opens choose the nearest bar within the configured one-minute tolerance.

### Liquidity

Each confirmed swing high/low and eligible previous-day, previous-week, or session high/low creates a typed liquidity pool. At least two same-side swings within two ticks form Equal Highs or Equal Lows at their arithmetic mean. The pool records its source feature, formed time, touch count, price, expected sweep direction, and swept time; it is not deleted after use.

### Sweep

A buy-side sweep requires a high at least one tick above a formed high-side pool and a close below the pool within the trigger bar plus one following bar. A sell-side sweep is the mirror: low at least one tick below and close above. The excursion, trigger/confirmation bars, source pool, and specialized Asia/London/PDH/PDL/PWH/PWL label are evidence. Gapped or incomplete trigger bars are skipped.

### Displacement

A bullish bar must close above its open, have body at least `1.0 * ATR`, range at least `1.2 * ATR`, and close location `(close-low)/(high-low) >= 0.70`. Bearish displacement mirrors this and requires close location `<= 0.30`. The engine records ATR, both multiples, close location, tick size, and whether the close penetrated the recent `left+right` bar range. The latter is evidence, not an additional gate.

### FVG and IFVG

For three same-contract, contiguous bars `A,B,C`, bullish FVG requires `C.low > A.high`; bearish requires `C.high < A.low`. Width must be at least one tick. The open interval and midpoint are persisted. Lifecycle timestamps record first partial touch, consequent-encroachment touch, full fill, and close-through invalidation. A bullish gap is invalidated by a close below its lower boundary plus the configured buffer; bearish is mirrored. Only that close-through creates an opposite-direction IFVG linked to the source FVG. Wick-only contact does not invert it.

### BOS and MSS

A close above the latest available, unbroken confirmed swing high is bullish structure break; a close below the equivalent swing low is bearish. Wicks do not qualify and each swing is broken once. A break is MSS only when it reverses the tracked prior structure state, the breaking bar is displacement, and there is either same-direction recent sweep context or a newly formed reversal extreme. Otherwise it is BOS.

### CISD

For each displacement, the engine searches the preceding eight bars for the last opposite candle. Bullish CISD requires a later close above that bearish candle's open; bearish is mirrored. Both reference and trigger bars plus the source displacement are retained.

### Order block and breaker

An order block exists only for a structure event with a prior same-direction displacement. Its full-candle zone is the last opposite candle within eight bars before the impulse. First overlap records `touchedAtUtc`; a bullish block is invalidated by a close below its low and a bearish block by a close above its high. A breaker requires that invalidated source block, its structural source, and the first later revisit of the same zone; its direction is flipped.

### Dealing range, premium/discount, and OTE

At each BOS/MSS, the latest confirmed swing low and high form a range when `low < high`. Equilibrium is `(low+high)/2`. Discount is low-to-midpoint; premium is midpoint-to-high; equilibrium is a band of ±1% of total range. Historical context reports a location only when the price at the requested timestamp is within that zone.

Bullish OTE is measured down from the range high: `[high-0.79*range, high-0.62*range]`, reference `high-0.705*range`. Bearish OTE is `[low+0.62*range, low+0.79*range]`, reference `low+0.705*range`. Decimal arithmetic is preserved.

### SMT

SMT compares relative confirmed structure, never absolute index points. If a leader makes a higher swing high or lower swing low, the detector finds same-timeframe swings on the other NQ/ES/YM instruments within ±5 minutes and compares each with its own prior swing. At least one non-confirmation creates divergence. A missing comparable instrument, open gap, or roll in the comparison window suppresses the SMT feature and emits a warning. Higher-high divergence maps bearish; lower-low divergence maps bullish.

## Evidence, lifecycle, and historical context

`IctFeature` is the typed common model. Its evidence includes canonical `MarketBar` foreign keys and roles (`Anchor`, `Trigger`, `Confirmation`, `Boundary`, `Invalidation`, `Context`), links to source features, exact timestamps/prices, detector version, and structured JSON values. Scenario links point back to contributing features. Runs, features, pools, session ranges, warnings, scenarios, factors, objectives, and outcomes are persisted; transient ATR series are regenerated.

Lifecycle changes are retained rather than deleting features. The timestamp-context endpoint reconstructs FVG/order-block state as of the requested time, hides not-yet-confirmed and already-invalidated features, and scopes results to the authenticated owner.

## No look-ahead and replay

Right-confirmed swings are visible only at `ConfirmedAtUtc`; structure and scenarios consider only features confirmed at or before their evaluation timestamp. Lifecycle transitions include their actual touch/invalidation time. Replay consumes NQ/ES/YM bar-close events in chronological order per instrument and maintains instrument/timeframe/session state. Before final calculation it proves every canonical base bar was observed; a future/unobserved bar fails the replay. Batch and replay use the same pipeline and parity tests compare canonical feature keys, state, confirmation, and invalidation.

## Gaps, rolls, staleness, and warnings

Cross-roll swing/FVG windows are rejected; aggregation carries source IDs and roll/gap flags. SMT is suppressed around a roll or gap. Incomplete sessions and insufficient history produce explicit warnings. A provider correction creates a `MarketBarRevision` and marks every overlapping completed analysis stale; the old analysis remains auditable and a fresh request generates a new input hash.

## Synthetic fixtures

The opt-in market fixture includes `BullishLiquiditySweepMssFvg`, `BearishLiquiditySweepMssFvg`, `BullishSmtReversal`, `BearishSmtReversal`, `IfvgReversal`, `OrderBlockMitigation`, `BreakerExample`, `OteRetracement`, and `AmbiguousOutcome`. These are deterministic test patterns labeled `SYNTHETIC-NOT-MARKET-TRUTH`, not historical examples.

## Boundaries

The engine analyzes stored OHLCV and therefore cannot infer intrabar ordering. When target and invalidation occur in the same bar the outcome is `Ambiguous`, never optimistically assigned. Static configuration is intentionally code/configuration-backed; there is no user-authored strategy DSL. Live feeds and incremental public alerts remain future work. AI may consume persisted evidence in a later milestone, but AI does not detect or modify v1 features.
