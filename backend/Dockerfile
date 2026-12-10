# syntax=docker/dockerfile:1

# Base images are pinned to exact patch versions so a rebuild is reproducible; bump them deliberately.

# ---- build (runs on the build host's architecture, cross-compiles for the target) ----
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0.405-alpine3.25 AS build
ARG TARGETARCH
ARG APP_VERSION=0.0.0-dev
WORKDIR /src

COPY global.json Tandem.sln ./
COPY src/Tandem.Api/Tandem.Api.csproj src/Tandem.Api/
COPY src/Tandem.Domain/Tandem.Domain.csproj src/Tandem.Domain/
COPY src/Tandem.Infrastructure/Tandem.Infrastructure.csproj src/Tandem.Infrastructure/
RUN dotnet restore src/Tandem.Api/Tandem.Api.csproj -a $TARGETARCH

COPY src/ src/
RUN dotnet publish src/Tandem.Api/Tandem.Api.csproj -c Release -a $TARGETARCH --no-restore -o /app \
    /p:UseAppHost=false /p:InformationalVersion=$APP_VERSION

# ---- dev (used by docker-compose.override.yml: source is bind-mounted, dotnet watch hot reloads) ----
FROM mcr.microsoft.com/dotnet/sdk:10.0.405-alpine3.25 AS dev
WORKDIR /src
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_USE_POLLING_FILE_WATCHER=true \
    DOTNET_WATCH_RESTART_ON_RUDE_EDIT=true
EXPOSE 8080
ENTRYPOINT ["dotnet", "watch", "run", "--project", "src/Tandem.Api", "--no-launch-profile"]

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-alpine3.25 AS runtime
ARG APP_VERSION=0.0.0-dev
LABEL org.opencontainers.image.title="tandem-api" \
      org.opencontainers.image.description="Tandem issue tracker API (.NET 10)" \
      org.opencontainers.image.source="https://github.com/KovacsPatrik2003/Tandem" \
      org.opencontainers.image.version=$APP_VERSION
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    APP_VERSION=$APP_VERSION
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
# Liveness only (no database check): see /health/live in Program.cs.
HEALTHCHECK --interval=10s --timeout=3s --start-period=40s --retries=3 \
    CMD wget -q --spider http://127.0.0.1:8080/health/live || exit 1
ENTRYPOINT ["dotnet", "Tandem.Api.dll"]
