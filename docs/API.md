# SELYTRIX API (v1)

Base path: `/api/v1/` on the SELYTRIX Core (default port 8090).
Authentication: `Authorization: Bearer <Core access token>` — except where noted.

## Public endpoints

| Method | Path | Purpose |
|---|---|---|
| GET | `/health` | Liveness probe, no auth (`{status, version, time}`) |
| GET | `/api/v1/bootstrap` | Core self-description (product, version, modules, requiresAuthentication). Used by onboarding step 2 *before* any credentials are sent |
| GET | `/api/v1/version` | Version information |

## Authenticated endpoints

| Method | Path | Purpose |
|---|---|---|
| GET | `/overview` | Aggregated status (host counts, checks, problems, CPU/RAM/Storage averages, source health, primary problem) |
| GET | `/statistics/catalog` | Available statistics (id, display name, category, unit, source) |
| GET | `/statistics` | Current values incl. freshness (`live/stale/offline/unavailable`) |
| GET | `/events` | Event list (`skip`, `take`, `status`, `severity`) |
| GET | `/events/{id}` | Event details with status history |
| POST | `/events/{id}/acknowledge` | Local acknowledgement |
| GET | `/resources` | Monitored systems (`?type=healthcheck|monitor64.host`) |
| GET | `/integrations` | Connector status |
| GET | `/integrations/node64/status` | Node64 status: version, module availability, OpenAPI fetch time, detected endpoints |
| POST | `/setup/node64/test` | Connection test (`{baseUrl, apiKey}`) → success/error/version/modules/warnings |
| PUT | `/setup/node64` | Save Node64 configuration (`{baseUrl, apiKey, healthchecksEnabled, monitor64Enabled}`) |
| GET | `/settings` | Core settings (intervals, name) |
| PUT | `/settings` | Update Core settings (validated: 10–3600 s) |

## SignalR hub

`/hubs/updates?access_token=<Core token>`

Server-push events:

- `overview.updated` – full overview snapshot
- `statistics.updated` – all current statistic values
- `event.created` / `event.updated` / `event.resolved`
- `integration.status_changed` / `connection.status_changed`

## Error format

```json
{ "error": "node64_auth_failed", "errorCode": "InvalidApiKey", "detail": "..." }
```

Node64 errors are passed through with stable error codes:
`node64_auth_failed` (401), `node64_forbidden` (403), `module_not_enabled` (404),
`node64_rate_limited` (429, honors Retry-After), `node64_error` (5xx),
`node64_unreachable` (timeout/network), `node64_invalid_response`.
