# Vps4You.Sdk (.NET 8 / C# 12)

Official zero-dependency .NET 8 SDK for the [VPS4You REST API v2](https://vps4you.hu/openapi.yaml).

Uses only `System.Net.Http.HttpClient` (`SocketsHttpHandler`) and `System.Text.Json` — zero external NuGet runtime dependencies.

## Installation

```bash
dotnet add package Vps4You.Sdk --version 2.2.0
```

## Quick Start

```csharp
using Vps4You.Sdk;

using var client = new Vps4YouClient(Environment.GetEnvironmentVariable("VPS4YOU_TOKEN")
    ?? throw new InvalidOperationException("Set VPS4YOU_TOKEN."));

try
{
    var servers = await client.Vps.ListAsync(new ListOptions { Page = 1, PerPage = 25 });
    Console.WriteLine($"Servers response: {servers}");

    var snapshot = await client.Snapshots.CreateAsync(
        12345,
        new { name = "pre-deploy", description = "Automated backup" },
        new RequestOptions { IdempotencyKey = "snap-example-12345" }
    );
    var actionId = snapshot.GetProperty("action").GetProperty("id").GetString()!;
    var completed = await client.WaitForActionAsync(actionId);
    Console.WriteLine($"Snapshot action status: {completed.GetProperty("status").GetString()}");
}
catch (RateLimitException ex)
{
    Console.Error.WriteLine($"Rate limited; retry after {ex.RetryAfter?.TotalSeconds ?? 0}s");
}
catch (Vps4YouException ex)
{
    Console.Error.WriteLine($"API error ({ex.ErrorCode}): {ex.Message}");
}
```

## Security Defaults

- HTTPS required by default (`http://` allowed only for `localhost`, `127.0.0.1`, `::1`, or explicit `AllowInsecureHttp = true`).
- TLS certificate verification is never disabled.
- `Vps4YouClient.ToString()`, `Vps4YouClientOptions.ToString()`, and all exception messages/`ToString()` redact bearer tokens (`v4y_live_...`).
- `SocketsHttpHandler` uses `AllowAutoRedirect = false` with a manual redirect loop (up to 5 redirects), stripping `Authorization`, `Proxy-Authorization`, `Cookie`, and `Idempotency-Key` on cross-origin redirects, refusing HTTPS-to-HTTP downgrades and cross-origin non-GET/HEAD redirects. Custom `HttpMessageHandler` chains with `AllowAutoRedirect = true` are rejected; if supplying a custom `HttpClient`, configure its handler with `AllowAutoRedirect = false`.
- Response bodies are capped at 16 MiB by default (checked on both `Content-Length` and streamed bytes).
- Retries (`429`, `502`, `503`, `504`) honor `Retry-After` (delta seconds or HTTP-date, capped at 60s). Non-idempotent `POST`/`PATCH` calls are **never** retried without a validated `Idempotency-Key` (8–128 printable ASCII chars `0x21..0x7E`).
- `CancellationToken` is accepted on every async method and `IDisposable` disposes only owned `HttpClient` instances.

## Testing

```bash
dotnet test Vps4You.Sdk.sln --configuration Release
```

## License

MIT
