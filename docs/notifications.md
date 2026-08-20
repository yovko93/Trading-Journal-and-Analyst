# Notifications

## Model

`UserNotification` is an authenticated user-owned, controlled message. It stores type, severity, title, safe message, read state, optional navigation URL, related weekly review/AI analysis/automation run IDs, and creation time. Titles and messages come from application templates, not AI output or arbitrary user templates.

`NotificationDelivery` records one channel lifecycle:

```text
Pending -> Sent
Pending -> Pending (bounded transient retry)
Pending -> Failed (permanent or exhausted)
Pending -> Disabled (server channel disabled)
```

It stores attempt/max attempts, next attempt, provider message ID, safe error code/reason, and terminal timestamps. `(UserNotificationId, Channel)` is unique. A filtered unique index prevents duplicate notification type/run records under concurrent completion.

## Channels

### In-app

In-app persistence is authoritative. It commits before optional external delivery and is queryable even when email fails. The Blazor authenticated shell polls unread count every 45 seconds, shows a bell badge, and links to `/notifications`. The page supports unread filtering, mark-read, mark-all-read, pagination, time/severity/type display, and controlled navigation actions.

### Email

`IEmailNotificationProvider` is provider-neutral. The included `LoggingEmailNotificationProvider` is development-safe: it logs a masked recipient plus notification ID/type/subject and does not log secrets, provider credentials, journal content, or an unmasked address.

Email is disabled by default:

```text
Notifications:Email:Enabled=false
Notifications:Email:Provider=Logging
Notifications:Email:FromAddress=
Notifications:Email:FromName=TradingCoach
Notifications:Email:MaxAttempts=3
```

Enabling email schedules a `DispatchNotification` durable job. If email is disabled at execution time, the delivery becomes `Disabled` and the job completes without affecting review status.

## Retry behavior

Transient provider failures use the scheduled-job exponential backoff and bounded attempt count. Permanent recipient/configuration/provider failures stop. The delivery and scheduled job retain only controlled error codes and safe reasons. External failure is isolated from weekly orchestration: it neither removes the in-app notification nor changes successful statistics/AI state.

## API

All endpoints require bearer authentication and derive the user ID from the principal:

```text
GET  /api/notifications?page=1&pageSize=25&isRead=false&type=WeeklyReviewReady&from=...&to=...
GET  /api/notifications/unread-count
POST /api/notifications/{id}/read
POST /api/notifications/read-all
```

Pagination is bounded to 100. Foreign notification IDs return `404`; no client-controlled user ID is accepted.

## Security

- No user-defined executable templates or SMTP host override exists.
- Action URLs are application-controlled relative routes.
- Email/API credentials are server-side configuration and never returned.
- Raw provider errors and journal/prompt content are not placed in notification diagnostics.
- User IDs appear only in appropriate structured server diagnostics.
- There is no generic notification send or scheduled-job execution endpoint.

## Production adapter boundary

A production email adapter should implement the existing provider interface, keep secrets in the deployment secret store, map provider errors into transient/permanent controlled categories, return a safe provider message ID, use an allow-listed sender configured by operators, and preserve cancellation. It should not change Application orchestration or notification templates.
