# Deployment

## SELYTRIX Core (UGREEN NAS)

See [deploy/nas/README.md](../deploy/nas/README.md) for the complete step-by-step guide
(directory layout, secrets, start, update, backup/restore, troubleshooting).

Key points:

- `docker compose` (v2 syntax), no root container, resource limits, healthcheck,
  restart policy, only port 8090 exposed to the LAN/VPN.
- Master key via Docker secret (`secrets/master_key.txt`).
- Access token for clients generated on first start.
- Monitoring continues when the Windows PC is off – the Core is the poller.

## SELYTRIX Desktop (Windows 11)

1. Publish self-contained:
   ```powershell
   dotnet publish src/Selytrix.Desktop -c Release -r win-x64 --self-contained
   ```
2. Compile the installer (Inno Setup 6):
   ```powershell
   iscc deploy/windows/installer.iss
   ```
3. Result: `dist/SELYTRIX-Setup-x64.exe` – single file, per-user install, no .NET
   installation needed (self-contained), no admin rights required.

Installer behavior:

- Per-user default (`PrivilegesRequired=lowest`).
- Optional autostart registry entry (HKCU Run, removed on uninstall).
- Updates preserve `%APPDATA%\Selytrix\settings.json` (outside `{app}`).
- Clean uninstall; secrets never stored client-side.

## Acceptance test (Definition of Done, PART 21)

The end-to-end flow – install EXE → onboarding → Core + Node64 connect → statistics in
the pill → real outage detected → notification → recovery → persistence across restarts –
is the release gate. Items requiring a live Node64 installation and NAS are marked for
verification against the user's environment (connector fixtures are based on the
official documentation; see tests).
