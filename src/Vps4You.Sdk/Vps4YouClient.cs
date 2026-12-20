using System.Text.Json;

namespace Vps4You.Sdk;

/// <summary>
/// Official zero-dependency .NET 8 / C# 12 client for the VPS4You REST API v2.
/// <see cref="ToString"/> always redacts the configured API token.
/// </summary>
public sealed class Vps4YouClient : IDisposable
{
    private static readonly TimeSpan DefaultPollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan DefaultWaitTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxPollIntervalFloor = TimeSpan.FromSeconds(10);

    private readonly Vps4YouHttpClient _http;

    public string BaseUrl => _http.BaseUrl;

    public AccountResource Account { get; }
    public VpsResource Vps { get; }
    public DomainsResource Domains { get; }
    public DnsResource Dns { get; }
    public WebResource Web { get; }
    public S3Resource S3 { get; }
    public VpnResource Vpn { get; }
    public SshKeysResource SshKeys { get; }
    public CloudInitResource CloudInit { get; }
    public WebhooksResource Webhooks { get; }
    public TokensResource Tokens { get; }
    public BillingResource Billing { get; }
    public AuditResource Audit { get; }
    public CatalogResource Catalog { get; }
    public ActionsResource Actions { get; }
    public OrganizationsResource Organizations { get; }
    public ProjectsResource Projects { get; }
    public SnapshotsResource Snapshots { get; }
    public GoldenImagesResource GoldenImages { get; }
    public FloatingIpsResource FloatingIps { get; }

    public Vps4YouClient(string apiKey)
        : this(new Vps4YouClientOptions { ApiKey = apiKey })
    {
    }

    public Vps4YouClient(Vps4YouClientOptions options)
    {
        _http = new Vps4YouHttpClient(options);
        Account = new AccountResource(_http);
        Vps = new VpsResource(_http);
        Domains = new DomainsResource(_http);
        Dns = new DnsResource(_http);
        Web = new WebResource(_http);
        S3 = new S3Resource(_http);
        Vpn = new VpnResource(_http);
        SshKeys = new SshKeysResource(_http);
        CloudInit = new CloudInitResource(_http);
        Webhooks = new WebhooksResource(_http);
        Tokens = new TokensResource(_http);
        Billing = new BillingResource(_http);
        Audit = new AuditResource(_http);
        Catalog = new CatalogResource(_http);
        Actions = new ActionsResource(_http);
        Organizations = new OrganizationsResource(_http);
        Projects = new ProjectsResource(_http);
        Snapshots = new SnapshotsResource(_http);
        GoldenImages = new GoldenImagesResource(_http);
        FloatingIps = new FloatingIpsResource(_http);
    }

    public Task<JsonElement> RequestAsync(
        string method,
        string path,
        IDictionary<string, string>? query = null,
        object? body = null,
        RequestOptions? options = null,
        bool sendAuth = true,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync(method, path, query, body, options, sendAuth, cancellationToken);

    public async Task<JsonElement> WaitForActionAsync(
        string actionId,
        TimeSpan? pollInterval = null,
        TimeSpan? timeout = null,
        Action<JsonElement>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        TimeSpan effectivePoll = pollInterval ?? DefaultPollInterval;
        TimeSpan effectiveTimeout = timeout ?? DefaultWaitTimeout;
        if (effectivePoll <= TimeSpan.Zero)
        {
            throw new Vps4YouException("pollInterval must be positive.", errorCode: "invalid_config");
        }
        if (effectiveTimeout <= TimeSpan.Zero)
        {
            throw new Vps4YouException("timeout must be positive.", errorCode: "invalid_config");
        }

        TimeSpan delay = effectivePoll;
        TimeSpan maxDelay = effectivePoll > MaxPollIntervalFloor ? effectivePoll : MaxPollIntervalFloor;
        DateTimeOffset deadline = DateTimeOffset.UtcNow + effectiveTimeout;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            JsonElement envelope = await Actions.GetAsync(actionId, null, cancellationToken).ConfigureAwait(false);
            if (envelope.ValueKind != JsonValueKind.Object
                || !envelope.TryGetProperty("data", out JsonElement action)
                || action.ValueKind != JsonValueKind.Object)
            {
                throw new ApiException("Invalid action response payload.", 0, "decode_error");
            }

            onProgress?.Invoke(action);

            string status = action.TryGetProperty("status", out JsonElement stEl) && stEl.ValueKind == JsonValueKind.String
                ? (stEl.GetString() ?? string.Empty)
                : string.Empty;

            if (status == "completed")
            {
                return action;
            }
            if (status == "failed" || status == "cancelled")
            {
                string code = $"action_{status}";
                string message = $"Action {actionId} ended with status {status}.";
                if (action.TryGetProperty("error", out JsonElement errEl) && errEl.ValueKind == JsonValueKind.Object)
                {
                    if (errEl.TryGetProperty("code", out JsonElement ec) && ec.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(ec.GetString()))
                    {
                        code = ec.GetString()!;
                    }
                    if (errEl.TryGetProperty("message", out JsonElement em) && em.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(em.GetString()))
                    {
                        message = _http.Redact(em.GetString());
                    }
                }
                throw new Vps4YouException(message, 0, code, null, action);
            }

            TimeSpan remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                throw new Vps4YouException($"Timed out waiting for action {actionId}.", 0, "wait_timeout", null, action);
            }

            TimeSpan wait = delay < remaining ? delay : remaining;
            await _http.DelayAsync(wait, cancellationToken).ConfigureAwait(false);
            double nextMs = Math.Min(delay.TotalMilliseconds * 1.5, maxDelay.TotalMilliseconds);
            delay = TimeSpan.FromMilliseconds(nextMs);
        }
    }

    public override string ToString()
    {
        return $"Vps4YouClient{{BaseUrl='{_http.BaseUrl}', ApiKey=[REDACTED]}}";
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
