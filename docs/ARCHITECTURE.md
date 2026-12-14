# Architecture

## Components

- **Selytrix.Desktop** – WinUI 3 client (tray, status pill, popup, onboarding, settings, chill mode, notifications). Never talks to Node64 directly.
- **Selytrix.Core** – ASP.NET Core modular monolith: REST API v1, SignalR gateway, event engine, statistics service, background sync, mDNS announcer, token auth.
- **Selytrix.Connectors** – Node64 HTTP client (resilient transport, OpenAPI evaluation, tolerant mapping).
- **Selytrix.Domain** – entities, enums, repository interfaces. No dependencies.
- **Selytrix.Contracts** – wire DTOs shared between Core and Desktop.
- **Selytrix.Infrastructure** – EF Core/SQLite persistence, AES-256-GCM secret protection.

## Data flow

1. `Node64SyncService` (BackgroundService) polls Node64 centrally: Healthchecks (30 s default),
   Monitor64 (60 s), events (30 s). Intervals are configurable (Core settings, 10–3600 s).
2. Snapshots are normalized, persisted (resources, metric snapshots, healthcheck snapshots,
   sync states) and cached in `MonitoringState` with freshness tracking.
3. The **Event Engine** deduplicates problems by deduplication key, escalates severity
   (dropping acknowledgements on critical escalation), resolves recovered problems and
   records every transition in `EventHistory`.
4. `StatisticsService` computes the dynamic statistic catalog (internal SELYTRIX IDs such as
   `hosts.online`, `monitor64.cpu.average`) with `Live/Stale/Offline/Unavailable` freshness.
   Metrics a host does not deliver are `Unavailable`, never fabricated.
5. The REST API and the SignalR hub serve the data to desktop clients, which may poll or
   subscribe. Multiple clients share one Node64 poller.

## Freshness discipline

When Node64 or the Core is unreachable, last known values are kept but marked stale;
stale values are never presented as live. Freshness decays automatically
(`MonitoringState.AgeOut`) when the sync interval is exceeded.

## Desktop architecture

- `App` – composition root; wires tray, pill, popup, chill mode, notifications.
- `TrayIconService` – `Shell_NotifyIcon` with state-colored placeholder icon and native context menu.
- `StatusPillWindow` – frameless overlay next to the system tray; `WS_EX_NOACTIVATE`,
  `WS_EX_TOOLWINDOW`, topmost, per-monitor DPI aware; never covers clock/tray icons.
- `ChillModeRotator` – single-value / rotation (3–30 s) / multi-stat modes with a priority
  alarm queue that temporarily overlays statistics; critical events can be pinned.
- `PopupWindow` – compact Fluent popup (460×560, acrylic): header, three key figures,
  main problem, current events, footer.
- `OnboardingWindow` – 6-step guided setup; re-openable from settings without data loss.
- `CoreClient` – REST + SignalR client with automatic reconnect.

## Extension points (spec PART 19)

New data sources implement a connector like the Node64 one and register an integration;
the event engine, statistics catalog and API are source-agnostic (categories + dedup keys).
