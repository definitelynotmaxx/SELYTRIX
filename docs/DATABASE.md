# Database

SQLite via Entity Framework Core 10 with migrations (`Selytrix.Core` runs
`Database.Migrate()` at startup). Database file: `<data dir>/selytrix.db`.

## Tables

### Integrations
`Id, Type, Name, BaseUrl, Enabled, SecretReference, LastSuccessAt, LastError, CreatedAt, UpdatedAt`
`SecretReference` holds an AES-256-GCM ciphertext ("SELY1…") – never the plaintext key.

### Resources
`Id, IntegrationId, ExternalId, Name, ResourceType, Status, LastSeenAt, MetadataJson`
Unique index `(IntegrationId, ExternalId)`. Types: `healthcheck`, `monitor64.host`.

### Events
`Id, IntegrationId, ExternalEventId, ResourceId, DeduplicationKey, Severity, Category,
Title, Description, ExternalStatus, FirstSeenAt, LastSeenAt, ResolvedAt, AcknowledgedAt, RawMetadataJson`
Indexes on dedup key, `(Status, Severity)` and `LastSeenAt`.

### EventHistory
`Id, EventId, PreviousStatus, NewStatus, ChangedAt, Reason`

### HealthcheckSnapshots
`Id, ExternalCheckId, Name, Status, LatencyMs, LastCheckedAt, SampledAt`

### MetricSnapshots
`Id, ResourceId, MetricName, MetricValue, Unit, RecordedAt`
Retention is configurable (`DataRetentionDays`, default 30; cleanup via `DeleteOlderThanAsync`).

### SyncState
`Id, IntegrationId, Endpoint, LastSuccessAt, LastError, ConsecutiveFailures, LastCursor`
Unique index `(IntegrationId, Endpoint)`.

### ClientRegistry
`Id, ClientName, CreatedAt, LastSeenAt, Enabled`

## Notes

- SQLite cannot `ORDER BY DateTimeOffset`: ordering for events/history/metrics happens in
  memory after bounded SQL fetches (documented in `EfEventRepository`).
- Chill-mode configuration lives **client-side** (`%APPDATA%\Selytrix\settings.json`),
  because multiple clients may display different statistics (spec PART 12).
- Node64 API keys never appear in plaintext anywhere in the database (see SECURITY.md).
