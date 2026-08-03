# Weekly statistics engine

## Deterministic contract

The same authenticated owner, account, completed week, eligible trade inputs, and `weekly-statistics-v1` calculation version produce the same summary, ordering, breakdown keys, equity values, findings, and SHA-256 input hash. All financial arithmetic uses `decimal`. The server's local time zone is never used.

The future AI layer may interpret these persisted results but must not recalculate authoritative metrics.

## Week boundaries and eligibility

A request contains a Monday `weekStartDate` and an IANA `timeZoneId`. The displayed end date is Sunday. The query range is:

```text
inclusive: local Monday 00:00 converted to UTC
exclusive: following local Monday 00:00 converted to UTC
```

The boundaries are converted separately, so a daylight-saving week may contain 167, 168, or 169 hours. Invalid zones, non-Mondays, and weeks whose exclusive end is still in the future are rejected.

Eligible trades must:

- belong to the authenticated user's selected account
- be `Closed` with non-null `ClosedAt`
- close at or after the inclusive start and before the exclusive end
- have execution data sufficient to recalculate realized gross and net P&L

Opening time does not select the week. A trade opened earlier and closed inside the period is included; a trade opened inside and closed later is accounted for in its closing week. Open, cancelled, incomplete, uncalculable, other-account, and other-user trades are excluded. Exclusions caused by unavailable realized values become calculation warnings.

## Snapshot and journal rules

Every eligible trade becomes `WeeklyReviewTradeSnapshot`. It stores identifiers, classification, timestamps, quantities, weighted execution prices, gross/net P&L, costs, planned risk, R, duration, and selected journal metrics. The source-trade foreign key is restrictive, while metric fields remain independent of later trade edits.

Journal fields are selected as follows:

1. Primary emotion: latest post-trade entry with a non-neutral emotion.
2. Fallback emotion: latest entry of any type with a non-neutral emotion.
3. No non-neutral value: `Neutral`.
4. Confidence: latest pre-trade entry with a confidence score.
5. Discipline: latest post-trade entry with a discipline score.

Ties use entry creation time followed by entry ID. Free text is never classified or interpreted.

## Metric definitions

Trades are ordered by `ClosedAt`, then `OpenedAt`, then source `TradeId`.

```text
Winner      = NetProfitLoss > 0
Loser       = NetProfitLoss < 0
Breakeven   = NetProfitLoss = 0

WinRate        = winners / all trades
LossRate       = losers / all trades
BreakevenRate  = breakeven / all trades

GrossProfit = sum of positive trade NetProfitLoss
GrossLoss   = absolute sum of negative trade NetProfitLoss
NetProfitLoss = GrossProfit - GrossLoss

AverageWinner = average net P&L of winners
AverageLoser  = average net P&L of losers (stored negative)
PayoffRatio   = AverageWinner / abs(AverageLoser)
ProfitFactor  = GrossProfit / GrossLoss
Expectancy    = WinRate × AverageWinner + LossRate × AverageLoser
              = NetProfitLoss / TradeCount
```

Rates are stored from 0 to 1. The UI formats them as percentages. Expectancy is account currency per trade. Profit factor is null with no losses, including an all-win week; decimal infinity and arbitrary caps are not stored. An empty week has zero counts/money and null rates, averages, ratios, durations, R values, and extrema.

R calculations include only non-null values:

- average R: arithmetic mean
- median R: sorted middle value; even sets use the arithmetic mean of two middle values
- best/worst R: maximum/minimum valid R

Missing R is not zero. When the trade has no stored R but has positive planned risk, snapshot R is `net P&L / planned risk`.

Duration is `ClosedAt - OpenedAt` in minutes. Negative durations are excluded from duration averages/medians and reported as a warning. Plan adherence is followed-plan count divided by total count. Breakeven resets both streaks. Largest loser remains negative.

## Equity curve and drawdown

The curve begins at zero:

```text
Cumulative = previous cumulative + trade net P&L
RunningPeak = max(0, every cumulative value so far)
Drawdown = Cumulative - RunningPeak
```

Each point stores drawdown as zero or negative. `MaximumDrawdown` is the positive magnitude of the most negative point. A new high resets drawdown to zero.

Percentage drawdown requires a reliable balance immediately before the first included trade. `TradingAccount.StartingBalance` is not assumed to be that balance. Until a balance ledger exists, point and summary drawdown percentages are null.

Example for trades `+100, -40, +80, -60`:

| Sequence | Cumulative | Peak | Drawdown |
| ---: | ---: | ---: | ---: |
| 1 | 100 | 100 | 0 |
| 2 | 60 | 100 | -40 |
| 3 | 140 | 140 | 0 |
| 4 | 80 | 140 | -60 |

Maximum drawdown is `60`.

## Breakdowns

Every complete dimension reconciles to weekly net P&L:

- instrument
- contract
- setup
- session
- entry weekday in the selected time zone
- entry hour in the selected time zone
- exit hour in the selected time zone
- direction
- plan adherence
- primary emotion

Keys are stable. Instrument and contract are uppercase. Setup values are trimmed and uppercased for the key, so `FVG`, `fvg`, and ` FVG ` share a group. A deterministic readable display value is retained. Empty setup, contract, or emotion values use `UNSPECIFIED`.

## Statistics-based findings

Default thresholds are:

```text
general pattern minimum: 3 trades
setup comparison minimum: 3 trades per setup
timing comparison minimum: 3 trades per session
materiality amount: 25 account-currency units
loss concentration: 50% of weekly losses
excessive same-day count: more than 6 trades
losing streak: 3 trades
```

Rules can produce:

- strongest profitable setup by expectancy, then net P&L
- weakest losing setup by expectancy, then net P&L
- plan-violation impact when both groups qualify and non-followed results materially trail
- best/worst sampled session when eligible sessions materially differ
- non-neutral emotion group with negative expectancy
- leading loss bucket for instrument, setup, session, weekday, entry hour, or exit hour
- a losing local trading day above the absolute trade-count threshold
- a losing streak at or above the configured threshold

Every finding uses `FindingSource.StatisticsEngine` and references its supporting source trades. Wording describes an observed association or underperformance in this sample. It does not claim causation, proof, guarantees, or statistical significance.

## Version, hash, and recalculation

The canonical SHA-256 input contains, in deterministic trade order:

- trade ID and UTC open/close timestamps
- instrument, contract, direction, session, bias, and setup
- plan flag
- entered/exited quantities and weighted prices
- gross P&L, commission, fees, and net P&L
- planned risk, R, and duration
- selected emotion, confidence, and discipline
- ordered tags and mistake assignments
- bounded trade notes, classification notes, and selected journal excerpt plus truncation flags

Each value is invariantly formatted and length-prefixed; uncontrolled JSON property ordering is not used.

If account, week, zone, version, and hash match a completed review, generation returns the existing review with `recalculated: false`. Changed or force-recalculated inputs are computed in memory first. Inside one transaction, equity points, breakdowns, snapshots, and statistics-engine findings are deleted in dependency order and rebuilt. Manual and future AI findings remain. Database rollback preserves the previous completed snapshot if replacement persistence fails.

If in-memory calculation fails, a safe `Failed` status and generic reason are persisted when practical. A failed recalculation does not delete the prior calculation children; persistence failures during replacement roll back the entire transaction and keep the previous completed database snapshot intact.

## Stale reviews

A calculated review is marked stale only when a source trade already represented by one of its snapshots changes a relevant input and its close time is inside the review's persisted UTC period for the same account. The old snapshots, statistics, equity curve, breakdowns, and findings remain readable. Review lists/details show the timestamp and reason. There is no automatic job: the user must call the existing generation endpoint (or click **Recalculate**) to rebuild calculation-owned children. Successful recalculation clears stale state and updates the hash; audit rows remain untouched.

## API and UI

Authenticated endpoints are documented in the README. All queries enforce account ownership and return 404 for another user's review. Page size is bounded to 100.

The Blazor list defaults to the most recently completed Monday-to-Sunday week in `America/New_York`. The details page displays the summary, persisted SVG equity curve, sortable breakdown tables, statistics-based findings with evidence links, and included trades.

## Known limitations

- generation is manual and synchronous
- there is no reliable pre-week balance ledger for percentage drawdown
- imported trades default to unknown session/setup and not-followed plan until the owner classifies them
- financially significant historical symbol corrections require a future projection-reconciliation workflow
- no AI provider, prompt, generated summary, scheduler, or background job is present
