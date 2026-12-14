# SELYTRIX

![GitHub stars](https://img.shields.io/github/stars/definitelynotmaxx/SELYTRIX?style=for-the-badge&logo=github) ![GitHub forks](https://img.shields.io/github/forks/definitelynotmaxx/SELYTRIX?style=for-the-badge&logo=github) ![GitHub issues](https://img.shields.io/github/issues/definitelynotmaxx/SELYTRIX?style=for-the-badge&logo=github) ![Last commit](https://img.shields.io/github/last-commit/definitelynotmaxx/SELYTRIX?style=for-the-badge&logo=github)

## 📑 Table of Contents

- [Description](#description)
- [Tech Stack](#tech-stack)
- [Quick Start](#quick-start)
- [Available Scripts](#available-scripts)
- [Project Structure](#project-structure)
- [Development Setup](#development-setup)
- [Contributors](#contributors)
- [Contributing](#contributing)

## 📝 Description

SELYTRIX — a software project built with .NET, Docker.

## 🛠️ Tech Stack

![.NET](https://img.shields.io/badge/.NET-512BD4?style=for-the-badge&logo=dotnet&logoColor=white) ![Docker](https://img.shields.io/badge/Docker-2496ED?style=for-the-badge&logo=docker&logoColor=white)

## ⚡ Quick Start

```bash

# 1. Clone the repository
git clone https://github.com/definitelynotmaxx/SELYTRIX.git

# Restore and run
dotnet restore && dotnet run
```

## 🚀 Available Scripts

- **run** — `dotnet run`
- **test** — `dotnet test`

## 📁 Project Structure

```
.
├── Directory.Build.props
├── Directory.Packages.props
├── Selytrix.slnx
├── assets
│   └── branding
│       └── app-icon-placeholder.png
├── deploy
│   ├── nas
│   │   └── docker-compose.yml
│   └── windows
│       └── installer.iss
├── docs
│   ├── API.md
│   ├── ARCHITECTURE.md
│   ├── CHANGELOG.md
│   ├── DATABASE.md
│   ├── DEPLOYMENT.md
│   ├── DESIGN.md
│   ├── NODE64.md
│   ├── PRD.md
│   └── SECURITY.md
├── dotnet-tools.json
├── src
│   ├── Selytrix.Connectors
│   │   ├── GlobalUsings.cs
│   │   ├── Node64
│   │   │   ├── Api
│   │   │   │   ├── Node64ApiException.cs
│   │   │   │   └── Node64Transport.cs
│   │   │   ├── Healthchecks
│   │   │   │   └── HealthchecksConnector.cs
│   │   │   ├── Mapping
│   │   │   │   └── JsonTolerant.cs
│   │   │   ├── Models
│   │   │   │   └── NormalizedModels.cs
│   │   │   ├── Monitor64
│   │   │   │   └── Monitor64Connector.cs
│   │   │   ├── Node64ClientOptions.cs
│   │   │   ├── Node64Connector.cs
│   │   │   └── Node64OpenApiAnalyzer.cs
│   │   ├── Selytrix.Connectors.csproj
│   │   └── ServiceCollectionExtensions.cs
│   ├── Selytrix.Contracts
│   │   ├── Api
│   │   │   └── ApiContracts.cs
│   │   ├── Events
│   │   │   └── EventContracts.cs
│   │   ├── Selytrix.Contracts.csproj
│   │   └── Statistics
│   │       └── StatisticsContracts.cs
│   ├── Selytrix.Core
│   │   ├── BackgroundJobs
│   │   │   └── Node64SyncService.cs
│   │   ├── Configuration
│   │   │   └── CoreSettings.cs
│   │   ├── Events
│   │   │   └── EventEngine.cs
│   │   ├── GlobalUsings.cs
│   │   ├── Monitoring
│   │   │   ├── MonitoringState.cs
│   │   │   └── OverviewService.cs
│   │   ├── Program.cs
│   │   ├── Properties
│   │   │   └── launchSettings.json
│   │   ├── Realtime
│   │   │   ├── MdnsAnnouncer.cs
│   │   │   └── UpdatesHub.cs
│   │   ├── Security
│   │   │   ├── CoreAccessToken.cs
│   │   │   └── CoreAuthHandler.cs
│   │   ├── Selytrix.Core.csproj
│   │   ├── appsettings.Development.json
│   │   └── appsettings.json
│   ├── Selytrix.Desktop
│   │   ├── App.xaml
│   │   ├── App.xaml.cs
│   │   ├── Assets
│   │   │   └── Branding
│   │   │       ├── app-icon-placeholder.ico
│   │   │       ├── app-icon-placeholder.png
│   │   │       └── splash-placeholder.png
│   │   ├── ChillMode
│   │   │   └── ChillModeRotator.cs
│   │   ├── Notifications
│   │   │   └── NotificationService.cs
│   │   ├── Onboarding
│   │   │   └── OnboardingWindow.cs
│   │   ├── Popup
│   │   │   └── PopupWindow.cs
│   │   ├── Selytrix.Desktop.csproj
│   │   ├── Services
│   │   │   ├── CoreClient.cs
│   │   │   ├── DesktopServices.cs
│   │   │   ├── DesktopSettings.cs
│   │   │   └── MdnsDiscovery.cs
│   │   ├── Settings
│   │   │   └── SettingsWindow.cs
│   │   ├── StatusPill
│   │   │   └── StatusPillWindow.cs
│   │   ├── Tray
│   │   │   └── TrayIconService.cs
│   │   ├── UiHelpers.cs
│   │   └── app.manifest
│   ├── Selytrix.Domain
│   │   ├── Entities
│   │   │   └── Entities.cs
│   │   ├── Enums
│   │   │   └── Enums.cs
│   │   ├── Interfaces
│   │   │   ├── ISecretProtector.cs
│   │   │   └── Interfaces.cs
│   │   ├── Models
│   │   │   └── Models.cs
│   │   └── Selytrix.Domain.csproj
│   └── Selytrix.Infrastructure
│       ├── Encryption
│       │   └── SecretProtection.cs
│       ├── Persistence
│       │   ├── Migrations
│       │   │   ├── 20261214162746_Initial.Designer.cs
│       │   │   ├── 20261214162746_Initial.cs
│       │   │   └── SelytrixDbContextModelSnapshot.cs
│       │   ├── Repositories.cs
│       │   ├── SelytrixDbContext.cs
│       │   └── SelytrixDbContextFactory.cs
│       └── Selytrix.Infrastructure.csproj
└── tests
    ├── Connector.Tests
    │   ├── Connector.Tests.csproj
    │   ├── HealthchecksMappingTests.cs
    │   ├── Monitor64MappingTests.cs
    │   └── UnitTest1.cs
    ├── Core.Tests
    │   ├── Core.Tests.csproj
    │   ├── EventEngineTests.cs
    │   └── UnitTest1.cs
    └── Domain.Tests
        ├── Domain.Tests.csproj
        ├── SecretProtectionTests.cs
        └── UnitTest1.cs
```

## 🛠️ Development Setup

### Docker
1. `docker build -t my-app .`
2. `docker run -p 3000:3000 my-app`

### .NET
1. Install the [.NET SDK](https://dotnet.microsoft.com/)
2. `dotnet restore && dotnet run`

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
