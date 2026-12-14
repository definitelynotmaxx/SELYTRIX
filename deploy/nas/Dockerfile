# SELYTRIX Core – container image (multi-stage build, non-root runtime).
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
WORKDIR /app
COPY --from=build /app/publish .

ENV SELYTRIX_DATA_DIR=/data \
    ASPNETCORE_URLS=http://+:8090
EXPOSE 8090
VOLUME /data

# The .NET runtime images ship a non-root user "app".
USER app

ENTRYPOINT ["dotnet", "Selytrix.Core.dll"]
