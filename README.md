# SELYTRIX

**Your infrastructure. In sight.**

![GitHub stars](https://img.shields.io/github/stars/definitelynotmaxx/SELYTRIX?style=for-the-badge&logo=github) ![GitHub forks](https://img.shields.io/github/forks/definitelynotmaxx/SELYTRIX?style=for-the-badge&logo=github) ![GitHub issues](https://img.shields.io/github/issues/definitelynotmaxx/SELYTRIX?style=for-the-badge&logo=github) ![Last commit](https://img.shields.io/github/last-commit/definitelynotmaxx/SELYTRIX?style=for-the-badge&logo=github)

SELYTRIX is a personal infrastructure assistant for Windows 11: your [Node64](https://node64.de)
monitoring data (**Healthchecks** + **Monitor64**) lives in your Windows taskbar as a
configurable status pill – powered by a self-hosted core that runs on your NAS in Docker.

```
Node64  ──(read-only API)──▶  SELYTRIX Core (NAS, Docker)  ──(REST + SignalR)──▶  SELYTRIX Desktop (Windows 11)
```

## ✅ Requirements

| Component | Runs on | Needs |
|---|---|---|
| **SELYTRIX Core** | your NAS / any Docker host | Docker + Docker Compose v2 |
| **SELYTRIX Desktop** | Windows 11 (x64) | .NET 10 SDK *only to build* – the finished app is self-contained |
| **Node64** | your network | an existing installation with an API key (read-only user recommended) |

## 🚀 Installation

### 1️⃣ SELYTRIX Core on your NAS (Docker)

**One command — that's it:**

```bash
git clone https://github.com/definitelynotmaxx/SELYTRIX.git
cd SELYTRIX/deploy/nas
docker compose up -d
```

Everything is set up automatically on first start:

- the image is built,
- the **master key** for secret encryption is generated (`data/master.key`),
- the **client access token** is generated (`data/access-token.txt`).

Then grab the **client access token** for step 3:

```bash
cat data/access-token.txt
```

> The Core API is authenticated: every Windows client needs this token.
> Prefer your own token? Set `SELYTRIX_ACCESS_TOKEN` in `docker-compose.yml`.
> Port **8090** stays inside your LAN/VPN – never port-forward it.

<details>
<summary>Troubleshooting / maintenance</summary>

```bash
docker compose logs -f                 # watch startup and sync activity
git pull && docker compose build && docker compose up -d   # update
docker compose stop && cp -a data ../backup-$(date +%F)    # backup
```

If your network blocks UDP 5353 (mDNS), set `SELYTRIX_DISABLE_MDNS=1` in
`docker-compose.yml` – discovery then falls back to manual address entry.
</details>

<details>
<summary>Alternatively: build the image on another machine</summary>

```bash
git clone https://github.com/definitelynotmaxx/SELYTRIX.git
cd SELYTRIX
docker build -t selytrix-core:1.0.0 -f deploy/nas/Dockerfile .
docker save selytrix-core:1.0.0 | ssh nas "docker load"
# then run deploy/nas/docker-compose.yml on the NAS (remove the build: section)
```
</details>

### 2️⃣ SELYTRIX Desktop on Windows 11

**Option A – download the installer (fastest):**

Grab [`SELYTRIX-Setup-x64.exe`](https://github.com/definitelynotmaxx/SELYTRIX/releases/latest)
from the Releases page and run it. Per-user install, no admin rights, no .NET needed.

**Option B – build it yourself:**

```powershell
git clone https://github.com/definitelynotmaxx/SELYTRIX.git
cd SELYTRIX
dotnet publish src/Selytrix.Desktop -c Release -r win-x64 --self-contained
# → src\Selytrix.Desktop\bin\Release\net10.0-windows10.0.19041.0\win-x64\publish\Selytrix.exe

# Optional: single-file setup EXE (requires Inno Setup 6 on PATH)
iscc deploy/windows/installer.iss        # → dist/SELYTRIX-Setup-x64.exe
```

**Option C – run directly from source:**

```powershell
dotnet run --project src/Selytrix.Desktop
```

### 3️⃣ Onboarding (once)

1. **Welcome** → `Get Started`
2. **Find Core** – automatic discovery via mDNS, or enter `http://<NAS-IP>:8090`
   manually plus the **access token** from step 1
3. **Connect Node64** – Node64 URL (e.g. `http://node64.lan:8080`) and API key,
   SELYTRIX tests the connection and reads the installed Node64 version + modules
4. **Modules** – activate Healthchecks / Monitor64
5. **Chill mode** – choose what the status pill shows permanently
6. **Done** – the tray icon and status pill appear with live data 🎉

## 📑 Table of Contents

- [Requirements](#-requirements)
- [Installation](#-installation)
- [Tech Stack](#%EF%B8%8F-tech-stack)
- [Development Setup](#%EF%B8%8F-development-setup)
- [Project Structure](#-project-structure)
- [Documentation](#-documentation)
- [Contributors](#-contributors)
- [Contributing](#-contributing)

## 🛠️ Tech Stack

![.NET](https://img.shields.io/badge/.NET%2010-512BD4?style=for-the-badge&logo=dotnet&logoColor=white) ![WinUI 3](https://img.shields.io/badge/WinUI%203-0078D4?style=for-the-badge&logo=windows&logoColor=white) ![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-512BD4?style=for-the-badge&logo=dotnet&logoColor=white) ![SQLite](https://img.shields.io/badge/SQLite-003B57?style=for-the-badge&logo=sqlite&logoColor=white) ![Docker](https://img.shields.io/badge/Docker-2496ED?style=for-the-badge&logo=docker&logoColor=white) ![Node64](https://img.shields.io/badge/Node64-56D6F5?style=for-the-badge&logo=serverfault&logoColor=white)

## 🛠️ Development Setup

```bash
# Build everything
dotnet build Selytrix.slnx

# Run all tests (28)
dotnet test

# Run the Core locally (Windows/Linux/macOS)
$env:SELYTRIX_DATA_DIR = "$PWD/data"      # bash: export SELYTRIX_DATA_DIR=$PWD/data
dotnet run --project src/Selytrix.Core --urls http://127.0.0.1:8090
cat data/access-token.txt                  # token for clients
```

## 📁 Project Structure

```
SELYTRIX/
├── src/
│   ├── Selytrix.Desktop        # WinUI 3 client: tray, status pill, popup, chill mode
│   ├── Selytrix.Core           # ASP.NET Core: API v1, SignalR, event engine, sync
│   ├── Selytrix.Connectors     # Node64 read-only connector + OpenAPI evaluation
│   ├── Selytrix.Domain         # Entities, enums, interfaces
│   ├── Selytrix.Contracts      # Shared DTOs (REST + SignalR)
│   └── Selytrix.Infrastructure # EF Core/SQLite, AES-256-GCM secret encryption
├── tests/                      # xUnit: mapping, event engine, crypto
├── deploy/
│   ├── nas/                    # docker-compose.yml + Dockerfile
│   └── windows/installer.iss   # Inno Setup → SELYTRIX-Setup-x64.exe
├── docs/                       # Architecture, API, Node64, Security, Design
└── assets/branding/            # Placeholder branding
```

## 📚 Documentation

- [Architecture](docs/ARCHITECTURE.md) · [API](docs/API.md) · [Node64 integration](docs/NODE64.md)
- [Security](docs/SECURITY.md) · [Database](docs/DATABASE.md) · [Design](docs/DESIGN.md)
- [Deployment](docs/DEPLOYMENT.md) · [Changelog](docs/CHANGELOG.md)

## 👥 Contributors

Thanks to everyone who has contributed to this project:

<p align="left">
<a href="https://github.com/definitelynotmaxx" title="definitelynotmaxx"><img src="https://avatars.githubusercontent.com/u/226768926?v=4&s=64" width="64" height="64" alt="definitelynotmaxx" style="border-radius:50%" /></a>
</p>

[See the full list of contributors →](https://github.com/definitelynotmaxx/SELYTRIX/graphs/contributors)

## 👥 Contributing

Contributions are welcome! Here's the standard flow:

1. **Fork** the repository
2. **Clone** your fork: `git clone https://github.com/definitelynotmaxx/SELYTRIX.git`
3. **Branch**: `git checkout -b feature/your-feature`
4. **Commit**: `git commit -m 'feat: add some feature'`
5. **Push**: `git push origin feature/your-feature`
6. **Open** a pull request

Please follow the existing code style and include tests for new behavior where applicable.

---

<div align="center">

[![Made with ReadmeBuddy](https://img.shields.io/badge/Made%20with-ReadmeBuddy-8B5CFF?style=for-the-badge&logo=markdown&logoColor=white)](https://readmebuddy.com)

<sub>Generate beautiful READMEs in seconds → <a href="https://readmebuddy.com">readmebuddy.com</a></sub>

</div>
