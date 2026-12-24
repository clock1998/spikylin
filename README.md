# Spikylin

Spikylin is a .NET 10 Razor Pages site with a Markdown blog and an S3-backed photo gallery.

## Local development

- Install the .NET 10 SDK and Node.js 22 or newer.
- From `Spikylin/`, install frontend dependencies with `npm ci`.
- Set S3 credentials in user secrets (never commit credentials):

  ```powershell
  dotnet user-secrets set "S3:AccessId" "<access-id>" --project Spikylin.csproj
  dotnet user-secrets set "S3:AccessSecret" "<access-secret>" --project Spikylin.csproj
  ```

- Run the app with `dotnet run --project Spikylin/Spikylin.csproj`.
- Run tests with `dotnet test Spikylin.sln` (use `-p:SkipTailwind=true` if Node is unavailable).

The `S3` settings are validated at startup. `Endpoint`, `WebsiteEndpoint`, `BucketName`, `AccessId`, and `AccessSecret` must be configured. The service account needs permission to list, read, write and delete objects used by gallery synchronization.

## Reverse proxy

The app processes `X-Forwarded-For` and `X-Forwarded-Proto` only from configured trusted proxies/networks. Set `ForwardedHeaders:KnownProxies` to the proxy IP, or `ForwardedHeaders:KnownNetworks` to its narrowly scoped CIDR. With Docker Compose, use `FORWARDED_HEADERS_KNOWN_PROXY` or `FORWARDED_HEADERS_KNOWN_NETWORK`; do not trust a broad subnet unless every host on it is trusted. The `/healthz/live` endpoint is liveness-only; `/healthz` also checks S3 readiness.

## Content security policy

Page-local scripts must use the per-response nonce from `SecurityHeadersMiddleware.ScriptNonceKey`, as the gallery page does. The policy does not allow `unsafe-eval`, so HTMX `hx-on` attributes cannot execute; attach HTMX event listeners from a nonce-bearing script instead. Do not cache HTML containing a nonce across responses.

## CI and container builds

Pull requests run the build and test workflow. ImageSharp 3.2+ requires a Six Labors license for Release builds; configure `SIXLABORS_LICENSE_KEY` as a GitHub Actions secret for container publication.
