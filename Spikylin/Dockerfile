# Runtime base
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
RUN apt-get update && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
EXPOSE 8080 8081

# Build stage
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release

# Install Node.js (for asset build)
RUN apt-get update && apt-get install -y curl \
    && curl -sL https://deb.nodesource.com/setup_20.x | bash - \
    && apt-get install -y nodejs \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /src

# 1) Restore NuGet
COPY ["Spikylin.csproj", "./"]
RUN dotnet restore "Spikylin.csproj"

# 2) Install NPM deps (use npm ci for reproducible installs when lockfile exists)
COPY ["package.json","package-lock.json*", "./"]
RUN if [ -f package-lock.json ]; then npm ci --prefer-offline --no-audit --progress=false; else npm install --no-audit --progress=false; fi

# 3) Copy source
COPY . .

# Publish
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
# SixLabors.ImageSharp 3.2+ requires a license key for Release builds.
# Provide it as an optional BuildKit secret: --secret id=sixlabors_license,env=SIXLABORS_LICENSE_KEY
RUN --mount=type=secret,id=sixlabors_license \
    LICENSE_KEY="$(cat /run/secrets/sixlabors_license 2>/dev/null || true)" && \
    dotnet publish "Spikylin.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore "-p:SixLaborsLicenseKey=$LICENSE_KEY"

# Final image (create non-root user)
FROM base AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:80
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 80

COPY --from=publish /app/publish .

USER $APP_UID

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD curl --fail --silent --show-error -H "X-Forwarded-Proto: https" http://localhost/healthz/live || exit 1

ENTRYPOINT ["dotnet", "Spikylin.dll"]