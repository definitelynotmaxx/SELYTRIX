# Deployment

## SELYTRIX Core (UGREEN NAS / any Docker host)

One command, everything automatic:

```bash
git clone https://github.com/definitelynotmaxx/SELYTRIX.git
cd SELYTRIX/deploy/nas
docker compose up -d
cat data/access-token.txt        # client access token
```

Key points:

- `docker compose` (v2 syntax), the image builds itself (multi-stage Dockerfile).
- Master key (`data/master.key`) and client access token (`data/access-token.txt`)
  are generated automatically on first start and persist in the `./data` volume.
- The entrypoint fixes data-directory permissions and drops to a non-root user (`gosu`).
- Resource limits, healthcheck and restart policy are configured.
- Monitoring continues when the Windows PC is off – the Core is the poller.
- Optional: set `SELYTRIX_ACCESS_TOKEN` to define the client token yourself.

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
