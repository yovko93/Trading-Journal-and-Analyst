# ICT scenarios and model library

Scenarios are deterministic research hypotheses built from persisted `ict-v1` features. They are not orders or financial advice. Each evaluation stores direction, state, score, factor weights, evidence feature IDs, entry zone, structural invalidation, objectives, model code, rule-set version, and historical outcome.

## Evaluation and score

The engine evaluates at each sweep, displacement, MSS, or CISD confirmation. Only active features already confirmed at that timestamp are visible; setup factors use a six-hour lookback.

| Factor | Points |
| --- | ---: |
| Same-direction sell-side/buy-side liquidity sweep | 2 |
| Same-direction displacement | 2 |
| Same-direction MSS | 3 |
| Same-direction CISD | 2 |
| Same-direction FVG/IFVG/OB/breaker point of interest | 1 |
| Same-direction SMT | 2 |
| Order block | 1 |
| OTE overlap | 1 |
| Bullish discount / bearish premium location | 1 |
| Higher-timeframe structure alignment | 1 |
| Active analytical-session timing | 1 |

Eligibility requires score at least 8 plus sweep, displacement, MSS or CISD, and a same-direction point of interest. A non-zero incomplete setup is `Watching`; zero is `NoTrade`. Scores are not probabilities.

## Static models

The `/api/ict/models` endpoint and `/ict-models` page expose these code-backed, versioned definitions:

| Code | Required | Optional |
| --- | --- | --- |
| `SWEEP_MSS_FVG` | liquidity sweep, displacement, MSS, FVG | SMT, OTE, order block |
| `SWEEP_CISD_FVG` | liquidity sweep, CISD, FVG | displacement, SMT |
| `SMT_SWEEP_MSS` | SMT, liquidity sweep, MSS | displacement, FVG |
| `OTE_CONTINUATION` | BOS, OTE | FVG, order block |
| `IFVG_REVERSAL` | IFVG, displacement | liquidity sweep, MSS, SMT |
| `ORDER_BLOCK_REPRICING` | order block, displacement, BOS or MSS structure | OTE, FVG |
| `BREAKER_MODEL` | breaker, BOS or MSS structure | SMT, FVG |

The most specific complete model is selected. If none is complete, the closest model and its missing conditions are retained so a `Watching` setup stays explainable.

## Entry, invalidation, and objectives

Entry uses the intersection of currently available same-direction FVG/IFVG/order-block/breaker, order-block, and OTE zones. If the zones do not overlap, the latest zone is used and this remains visible in evidence. Bullish invalidation is the latest confirmed structural swing low below current price; bearish invalidation is the latest confirmed swing high above it. The rule code states close below/above that structural extreme. Missing invalidation is explicitly `NO_STRUCTURAL_INVALIDATION` and prevents a meaningful historical trigger outcome.

Up to three nearest unswept opposing liquidity features beyond current price are objectives. Every entry, invalidation, objective, and satisfied factor links to the exact feature row that produced it.

## Historical outcomes

Only `Eligible` scenarios with a complete entry zone and invalidation can trigger. Entry is the first subsequent bar whose range overlaps the zone; evaluation then examines at most 24 bars. The first objective is the target. Results are `TargetReached`, `Invalidated`, `Expired`, `NotTriggered`, or `Ambiguous`. Maximum favorable/adverse excursion is measured from the entry-zone midpoint.

OHLC cannot reveal which side occurred first inside one candle. If a bar reaches target and invalidation together, both timestamps are stored and status is `Ambiguous`. This result is deliberately excluded from win/loss guessing.

## API filters and research metrics

Scenario queries support time bounds, direction, state, minimum score, and bounded pagination. Performance returns counts for scenarios, triggered, target reached, invalidated, ambiguous, and not triggered plus average MFE/MAE. It is descriptive research output, not a backtest with fills, slippage, commissions, or execution assumptions.
