# Changelog

## 1.0.0 – initial development release

### Core
- Node64 connector: resilient read-only transport (Bearer auth, status mapping per PART 4.7,
  exponential backoff + jitter, `Retry-After` support, fingerprint pinning).
- OpenAPI evaluation of the actual Node64 installation (version, module availability, endpoints).
- Healthchecks + Monitor64 normalization (tolerant mapping, no invented fields).
- Event engine: deduplication, severity escalation, recovery detection, history.
- Statistics catalog with freshness classification (live/stale/offline/unavailable).
- REST API v1 (overview, statistics, events, resources, integrations, setup, settings)
  with Bearer token authentication; SignalR hub `/hubs/updates` with live events.
- Central polling: desktop clients never query Node64 directly.
- AES-256-GCM secret storage with external master key (env/Docker secret).
- mDNS announcement of `_selytrix._tcp.local`.

### Desktop
- WinUI 3 client (Windows App SDK 2.7.2, .NET 10).
- Tray integration (Shell_NotifyIcon) with state colors and context menu.
- Status pill overlay (frameless, WS_EX_NOACTIVATE/TOOLWINDOW, DPI-aware, multi-monitor).
- Fluent popup (acrylic, 460×560): header, key figures, main problem, events, footer.
- Chill mode: single value / rotation (3–30 s) / multi-stat with alarm overlay queue.
- Six-step onboarding incl. mDNS discovery, Node64 connection test with HTTP warning.
- Windows notifications (AppNotificationManager) with priorities and quiet times.
- Settings area (general, chill mode, notifications, connections).

### Packaging
- Docker Compose deployment for the NAS (secrets, healthcheck, limits, non-root).
- Inno Setup script producing `SELYTRIX-Setup-x64.exe` (per-user, self-contained, autostart).

### Package pins
- .NET SDK 10.0.405, EF Core 10.0.16, Windows App SDK 2.7.2, Windows SDK Build Tools 10.0.28000.3231.

### Known gaps (tracked for 1.1)
- Multi-monitor taskbar re-anchoring on display changes is handled at startup only.
- UI automation tests for onboarding/pill are manual checklists pending a test VM.
- Events polling interval uses the Monitor64 cadence in this release.
