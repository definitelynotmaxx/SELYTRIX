# PRD (Product Requirements Document)

The complete product requirements are defined in the master development prompt
provided by the client (SELYTRIX – Personal Infrastructure Assistant, PARTs 1–21).
This document records the implementation status and interpretation decisions.

## Implementation status

| Requirement area | Status |
|---|---|
| Node64 integration (Healthchecks, Monitor64, OpenAPI evaluation, read-only) | Implemented, based on official docs (docs/NODE64.md) |
| Core backend (API v1, SignalR, event engine, statistics, sync) | Implemented |
| Event engine (dedup, priorities, recovery, history) | Implemented + unit tested |
| Statistics catalog with freshness (live/stale/offline/unavailable) | Implemented |
| Secret encryption (AES-256-GCM, external master key) | Implemented + unit tested |
| Onboarding (6 steps, mDNS discovery, Node64 test flow) | Implemented |
| Chill mode (single/rotation/multi-stat, alarm overlay) | Implemented |
| Tray, status pill, popup (Fluent design per PART 9/10) | Implemented (placeholder branding) |
| Notifications (priorities, quiet times) | Implemented |
| Settings (general, chill mode, data, notifications, connections) | Implemented |
| Docker Compose deployment (NAS) | Provided (deploy/nas) |
| Inno Setup installer (single EXE, per-user, self-contained) | Provided (deploy/windows) |
| Tests (mapping, event engine, crypto; 28 passing) | Implemented |
| End-to-end acceptance test against a real Node64/NAS (PART 21) | Requires the customer's environment – see docs/DEPLOYMENT.md |

## Interpretation decisions

1. **Core access token**: The spec requires authenticated Core connections but the
   onboarding steps only mention Node64 credentials. The Core therefore generates an
   access token at first start (or via `SELYTRIX_ACCESS_TOKEN`), which is entered in
   onboarding step 2 ("Advanced Connection Settings"). `/bootstrap` stays unauthenticated
   so the Core can be verified before any credentials are sent (PART 5.2).
2. **Node64 module names**: Modules are detected from `/api/modules` (documented shape:
   name/version/enabled/running) with endpoint probing as a version fallback.
3. **Event intervals**: The events sync currently follows the Healthchecks cadence;
   a dedicated event interval setting exists in Core settings.
4. **Node64 version floor**: Monitor64 endpoints require Node64 ≥ 1.5.2 (documented);
   the OpenAPI evaluation reports their absence as `MODULE NOT ENABLED` rather than failing.
5. **.NET 10 + EF Core 10.0.16 / Windows App SDK 2.7.2**: current stable LTS-compatible
   versions at implementation time (EF Core 11 targets .NET 11 and is not yet usable here).
