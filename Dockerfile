# =============================================================================
# Multi-stage Dockerfile for E128.Reference.Web
#
# Build:   podman build -t e128-reference-web .
# Run:     podman run -p 8080:8080 e128-reference-web
# =============================================================================

# --- Stage 1: Restore ---
FROM mcr.microsoft.com/dotnet/sdk:11.0-resolute AS restore
WORKDIR /src

# Restore inputs stay separate from source so code edits reuse this layer.
COPY global.json nuget.config Directory.Packages.props Directory.Build.props Directory.Build.targets ./
COPY src/E128.Reference.Core/E128.Reference.Core.csproj src/E128.Reference.Core/
COPY src/E128.Reference.Web/E128.Reference.Web.csproj src/E128.Reference.Web/

RUN dotnet restore src/E128.Reference.Web/E128.Reference.Web.csproj

# --- Stage 2: Build ---
FROM restore AS build
WORKDIR /src

COPY .globalconfig .editorconfig BannedSymbols.txt ./
COPY src/E128.Reference.Core/ src/E128.Reference.Core/
RUN dotnet build src/E128.Reference.Core/E128.Reference.Core.csproj \
    --configuration Release \
    --no-restore

# Web-only edits reuse the restored packages and compiled Core project.
COPY src/E128.Reference.Web/ src/E128.Reference.Web/
RUN dotnet publish src/E128.Reference.Web/E128.Reference.Web.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish

# --- Stage 3: Runtime ---
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute AS runtime

# curl is needed for the HEALTHCHECK below
RUN apt-get update && \
    apt-get install -y --no-install-recommends curl && \
    rm -rf /var/lib/apt/lists/* /var/cache/apt/*

WORKDIR /app

# Non-root user (APP_UID provided by Microsoft .NET images)
USER $APP_UID

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
    CMD curl --fail --silent http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "E128.Reference.Web.dll"]
