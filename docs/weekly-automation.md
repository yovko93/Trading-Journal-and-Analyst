# Weekly automation

## Purpose and boundary

Weekly automation orchestrates the existing deterministic weekly statistics and optional Weekly AI Review. It does not calculate trades, call OpenAI directly, ingest market data, generate signals, or execute orders.

Automation is disabled by default. A user explicitly enables one owned `WeeklyReviewAutomationSettings` record and selects one or more active trading accounts. Each account produces an independent `WeeklyAutomationRun`; failure for one account does not stop the others.

## Schedule semantics

`TimeZoneId`, `RunDay`, and `RunTimeLocal` define an IANA wall-clock schedule. The occurrence reviews the previous completed Monday-to-Sunday week, never the week containing the occurrence. For Monday 24 August 2026 at 08:00 America/New_York, the review is 17–23 August.

The server and browser local zones are not authoritative. The resolved execution instant is stored in UTC.

- Normal local times use the zone offset at that date/time.
- A DST gap advances minute-by-minute to the first valid local instant after the gap.
- An ambiguous fall-back time uses the larger offset, which maps to the earlier UTC occurrence.
- An invalid IANA ID is rejected before settings are saved.

`IWeeklyScheduleCalculator` is pure and independently tested for normal conversion, previous-week selection, next/missed occurrences, DST gap/overlap, invalid zones, and determinism.

## Durable discovery and catch-up

The Worker scheduler loop runs every `Automation:Scheduler:PollIntervalSeconds` (60 by default). It calculates the most recent occurrence at or before now and creates it only when it is within `CatchUpDays` (7 by default). Starting the Worker after the exact scheduled minute therefore catches up without creating years of history.

Disabled settings and inactive/deactivated accounts are ignored. A deterministic SHA-256 `ScheduleKey` includes user, account, settings, week, and job type. The unique database index and atomic insertion of `WeeklyAutomationRun` plus `ScheduledJob` make concurrent schedulers and restarts idempotent.

## Scheduled jobs and leases

The initial job types are coarse-grained:

- `GenerateWeeklyReview`
- `DispatchNotification`

Workers claim due jobs with PostgreSQL `FOR UPDATE SKIP LOCKED`. Claiming records the lease owner/acquisition/expiry and increments the attempt. A valid lease cannot be stolen; an expired lease can be reclaimed. Provider/email I/O never holds a database transaction. Shutdown cancellation is respected.

Transient failures use bounded exponential backoff plus deterministic jitter. Permanent failures and exhausted attempts stop. Payload JSON must deserialize into one of the known internal payload contracts; there is no generic job creation or execution API.

## Statistics and AI orchestration

The scheduled processor calls `IWeeklyReviewService` using the persisted user/account/week. Current identical statistics are reused. Stale or changed input is recalculated through the same deterministic workflow and transaction rules as a manual generation.

After statistics:

- zero eligible trades: complete without AI as `NO_ELIGIBLE_TRADES` and notify informationally;
- AI not selected: complete as `AI_NOT_REQUESTED`;
- OpenAI globally disabled: retain statistics as `AI_PROVIDER_DISABLED`;
- automatic daily limit reached: retain statistics as `AI_DAILY_LIMIT_REACHED`;
- configured monthly budget reached: retain statistics as `AI_MONTHLY_BUDGET_REACHED`;
- eligible AI: call the existing application enqueue boundary, never the provider directly.

Privacy flags and output language are copied from the automation settings into the existing canonical AI input. Existing analysis identity/idempotency is reused. The automation run remains `GeneratingAi` while the durable `AgentRun` is pending/running. AI completion links the analysis and completes the orchestration. Terminal AI failure preserves deterministic statistics and becomes partial success.

## Budget and pricing behavior

`AiPricing` is an operator-approved static catalog with version, optional effective date, and per-million input/cached/output USD rates. It is not scraped. An estimate is unavailable when the exact model is missing or required prices are null.

Monthly budget enforcement is optional per user. It applies only when all completed analyses in the applicable local month have known costs; missing pricing disables monetary enforcement rather than guessing. Statistics still run. `MaxAutomaticAiAnalysesPerDay` remains a non-monetary safeguard and counts automation runs in the configured local day. Manual AI requests are deliberately not included.

## Notifications

Controlled templates create ready, zero-trade, partial-success, and failure notifications. In-app persistence is authoritative and committed independently of external delivery. Optional email creates a separate delivery record/job. Email retries never change a successful review or delete the in-app notification. See [notifications.md](notifications.md).

## API and UI

Authenticated API:

```text
GET  /api/automation/weekly-review/settings
PUT  /api/automation/weekly-review/settings
GET  /api/automation/weekly-review/next-run
GET  /api/automation/weekly-review/history
GET  /api/automation/weekly-review/history/{runId}
POST /api/automation/weekly-review/history/{runId}/retry
GET  /api/automation/weekly-review/ai-usage
```

Blazor routes:

```text
/settings/automation
/settings/automation/history
/settings/ai-usage
/notifications
```

Manual automation retry is owner-only and accepts only `Failed` or `CompletedWithoutAi`; it retains completed statistics and schedules only the incomplete stage.

## Configuration

```text
Automation:Scheduler:Enabled=true
Automation:Scheduler:PollIntervalSeconds=60
Automation:Scheduler:JobPollIntervalSeconds=5
Automation:Scheduler:LeaseDurationSeconds=120
Automation:Scheduler:CatchUpDays=7
Automation:Scheduler:MaxJobAttempts=3
```

Both API and Worker need consistent operational/AI pricing configuration. Only the Worker receives provider/email secrets. The API never returns those settings.

## Known limitations

- Only one weekly schedule exists per user, with multiple selected accounts.
- Only the most recent occurrence inside the catch-up window is created.
- The included email provider logs safe metadata; production delivery needs a provider adapter.
- Costs are estimates from approved configuration, not provider billing records.
- There is no admin queue UI, mobile push, SMS, chat notification, or dynamic job/template editor.

