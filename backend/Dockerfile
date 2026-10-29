# syntax=docker/dockerfile:1

# ---- build (runs on the build host's architecture, cross-compiles for the target) ----
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
ARG TARGETARCH
WORKDIR /src

COPY global.json Tandem.sln ./
COPY src/Tandem.Api/Tandem.Api.csproj src/Tandem.Api/
COPY src/Tandem.Domain/Tandem.Domain.csproj src/Tandem.Domain/
COPY src/Tandem.Infrastructure/Tandem.Infrastructure.csproj src/Tandem.Infrastructure/
RUN dotnet restore src/Tandem.Api/Tandem.Api.csproj -a $TARGETARCH

COPY src/ src/
RUN dotnet publish src/Tandem.Api/Tandem.Api.csproj -c Release -a $TARGETARCH --no-restore -o /app /p:UseAppHost=false

# ---- dev (used by docker-compose.override.yml: source is bind-mounted, dotnet watch hot reloads) ----
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS dev
WORKDIR /src
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_USE_POLLING_FILE_WATCHER=true \
    DOTNET_WATCH_RESTART_ON_RUDE_EDIT=true
EXPOSE 8080
ENTRYPOINT ["dotnet", "watch", "run", "--project", "src/Tandem.Api", "--no-launch-profile"]

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Tandem.Api.dll"]
