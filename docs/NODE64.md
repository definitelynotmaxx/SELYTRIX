# Node64 Integration

SELYTRIX integrates Node64 (https://node64.de) as its primary data source, read-only
(spec PART 4). The connector is based on the **official Node64 local API documentation**
(https://node64.de/en/docs/api) and validates every installation against its own
OpenAPI 3.1 description.

## Connection

| Item | Value |
|---|---|
| Base URL | `http://<node>:8080/api/` (HTTP and HTTPS on the same port) |
| Authentication | `Authorization: Bearer node64_…` |
| Reference | `/api/docs` and `/api/openapi.json` on the node |
| Error format | JSON `{"error": "..."}`, 404 = endpoint unknown **or module disabled** |
| Rate limit | 429 with `Retry-After: 10` |

## Connection test flow (onboarding step 3)

1. `GET /api/health` (no auth) → reachability + Node64 version.
2. `GET /api/modules` (Bearer) → authentication + module states (`enabled`, `running`, `last_error`).
3. `GET /api/openapi.json` → OpenAPI evaluation: version, available paths, required
   SELYTRIX endpoints present. Missing endpoints are reported, never guessed.
4. Fallback probing of `/api/checks` and `/api/monitor64/overview` for older versions.

Disabled modules surface as `MODULE NOT ENABLED` with instructions to enable the
module in Node64 – this is not an authentication error.

## Endpoints used (read-only)

| Module | Endpoint | Purpose |
|---|---|---|
| Healthchecks | `GET /api/checks` | All checks incl. state, group, tags, latency, last run |
| Healthchecks | `GET /api/checks/{token}/stats?range=` | Availability + latency (1h/24h/7d/30d/1y) |
| Healthchecks | `GET /api/events` | Event log across checks |
| Healthchecks | `GET /api/incidents` | Incidents (open detection via missing `ended_at`) |
| Healthchecks | `GET /api/maintenance` | Maintenance windows |
| Monitor64 | `GET /api/monitor64/overview` | Dashboard summary (Node64 ≥ 1.5.2) |
| Monitor64 | `GET /api/monitor64/hosts` | Hosts with services (CPU, RAM, filesystems, disks incl. SMART, temperatures, network, Docker, updates, …) |
| Monitor64 | `GET /api/monitor64/problems` | Open problems with level/timeline |
| Monitor64 | `GET /api/monitor64/maintenance` | Maintenance windows |
| Monitor64 | `GET /api/monitor64/series` | Time series |

## State mapping

Node64 check states (documented: OK, Down, Stabilizing, Flapping, Dependent,
Partially down, Not monitored, Quota used up, Pending, Paused) are normalized to
`OK / DOWN / STABILIZING / FLAPPING / PARTIALLY_DOWN / NOT_MONITORED / QUOTA / PENDING / PAUSED`.
`state.unchecked: true` maps to `NOT_MONITORED`.

Monitor64 problem levels map: `critical/down → Critical`, `warning → Warning`, others → Information.
An unreachable host produces exactly one `High` event ("unreachable") – not one per service.

## Robustness rules

- **No invented endpoints or JSON fields.** Field candidates come from the official
  documentation; the OpenAPI evaluation confirms what the installed Node64 actually exposes.
- Unknown/missing JSON fields stay `null`; the UI marks those values `Unavailable`
  and hides them automatically in the chill mode.
- Version differences are tolerated; the Node64 version and detected modules are
  visible in the integration status (`GET /api/v1/integrations/node64/status`).
- HTTP vs HTTPS: HTTP triggers a plaintext warning before the API key is sent.
  Self-signed certificates are supported via SHA-256 fingerprint pinning – never by
  disabling TLS validation.

## Read-only guarantee (spec PART 4.6)

SELYTRIX only issues `GET` requests against Node64. It never creates, changes or
deletes checks, modules, maintenance windows, configuration or external access.
The user should create a dedicated Node64 read-only user; API keys inherit the
permissions of their user (Node64 ≥ 1.7.0). SELYTRIX detects and reports the
documented limitation when the installed Node64 does not support read-only users.
