# SELYTRIX Core – container image (multi-stage build, non-root runtime).
#
# Everything is automatic on first start:
# - master key (data/master.key) and client access token (data/access-token.txt)
#   are generated inside the data volume; no manual secret setup required.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first for better layer caching.
COPY Directory.Build.props Directory.Build.props
COPY Directory.Packages.props Directory.Packages.props
COPY Selytrix.slnx Selytrix.slnx
COPY src/Selytrix.Domain/Selytrix.Domain.csproj src/Selytrix.Domain/
COPY src/Selytrix.Contracts/Selytrix.Contracts.csproj src/Selytrix.Contracts/
COPY src/Selytrix.Infrastructure/Selytrix.Infrastructure.csproj src/Selytrix.Infrastructure/
COPY src/Selytrix.Connectors/Selytrix.Connectors.csproj src/Selytrix.Connectors/
COPY src/Selytrix.Core/Selytrix.Core.csproj src/Selytrix.Core/
RUN dotnet restore src/Selytrix.Core/Selytrix.Core.csproj

COPY src/ src/
RUN dotnet publish src/Selytrix.Core -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final

# gosu lets the entrypoint drop from root to the non-root "app" user.
RUN apt-get update \
    && apt-get install -y --no-install-recommends gosu \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .
COPY deploy/nas/entrypoint.sh /usr/local/bin/entrypoint.sh
RUN chmod +x /usr/local/bin/entrypoint.sh

ENV SELYTRIX_DATA_DIR=/data \
    ASPNETCORE_URLS=http://+:8090
EXPOSE 8090
VOLUME /data

ENTRYPOINT ["/usr/local/bin/entrypoint.sh"]
CMD ["dotnet", "Selytrix.Core.dll"]
