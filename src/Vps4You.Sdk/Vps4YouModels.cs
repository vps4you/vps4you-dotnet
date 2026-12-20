using System.Text.Json.Serialization;

namespace Vps4You.Sdk;

/// <summary>
/// Configuration options for <see cref="Vps4YouClient"/>.
/// <see cref="ToString"/> always redacts <see cref="ApiKey"/>.
/// </summary>
public sealed class Vps4YouClientOptions
{
    public const string DefaultBaseUrl = "https://vps4you.hu/api/v2";
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);
    public const int DefaultMaxRetries = 2;
    public const int HardMaxRetries = 10;
    public static readonly TimeSpan DefaultMaxRetryAfter = TimeSpan.FromSeconds(60);
    public const int DefaultMaxResponseBytes = 16 * 1024 * 1024;
    public const string SdkVersion = "2.2.0";

    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = DefaultBaseUrl;
    public TimeSpan Timeout { get; set; } = DefaultTimeout;
    public int MaxRetries { get; set; } = DefaultMaxRetries;
    public TimeSpan MaxRetryAfter { get; set; } = DefaultMaxRetryAfter;
    public int MaxResponseBytes { get; set; } = DefaultMaxResponseBytes;
    public string? UserAgent { get; set; }
    public bool AllowInsecureHttp { get; set; }
    /// <summary>
    /// Optional caller-owned <see cref="System.Net.Http.HttpClient"/>.
    /// Must be backed by a handler configured with <c>AllowAutoRedirect = false</c>
    /// so the SDK can enforce cross-origin header stripping and HTTPS downgrade protection.
    /// Not disposed when <see cref="Vps4YouClient.Dispose"/> is called.
    /// </summary>
    public HttpClient? HttpClient { get; set; }

    /// <summary>
    /// Optional custom <see cref="System.Net.Http.HttpMessageHandler"/>.
    /// Any <see cref="SocketsHttpHandler"/> or <see cref="HttpClientHandler"/> in the handler chain
    /// must set <c>AllowAutoRedirect = false</c>.
    /// </summary>
    public HttpMessageHandler? HttpMessageHandler { get; set; }
    public Func<TimeSpan, CancellationToken, Task>? DelayAsync { get; set; }

    public override string ToString()
    {
        return $"Vps4YouClientOptions{{BaseUrl='{BaseUrl}', Timeout={Timeout}, MaxRetries={MaxRetries}, "
            + $"MaxRetryAfter={MaxRetryAfter}, MaxResponseBytes={MaxResponseBytes}, "
            + $"AllowInsecureHttp={AllowInsecureHttp}, ApiKey=[REDACTED]}}";
    }
}

/// <summary>
/// Per-request options including <c>Idempotency-Key</c>, <c>dry_run</c>, custom headers, and timeout override.
/// </summary>
public sealed class RequestOptions
{
    public string? IdempotencyKey { get; set; }
    public bool DryRun { get; set; }
    public IDictionary<string, string>? Headers { get; set; }
    public TimeSpan? Timeout { get; set; }
}

/// <summary>
/// Pagination query parameters for API v2 list endpoints.
/// </summary>
public sealed class ListOptions
{
    public int? Page { get; set; }
    public int? PerPage { get; set; }

    public Dictionary<string, string> ToQueryDictionary()
    {
        var query = new Dictionary<string, string>(StringComparer.Ordinal);
        if (Page.HasValue && Page.Value > 0)
        {
            query["page"] = Page.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (PerPage.HasValue && PerPage.Value > 0)
        {
            query["per_page"] = PerPage.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        return query;
    }
}

public sealed class PaginationMeta
{
    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("per_page")]
    public int PerPage { get; set; }

    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("total_pages")]
    public int TotalPages { get; set; }

    [JsonPropertyName("truncated")]
    public bool Truncated { get; set; }
}

public sealed class ListResponse<T>
{
    [JsonPropertyName("data")]
    public List<T> Data { get; set; } = new();

    [JsonPropertyName("meta")]
    public PaginationMeta Meta { get; set; } = new();
}

public sealed class SingleResponse<T>
{
    [JsonPropertyName("data")]
    public T? Data { get; set; }

    [JsonPropertyName("warnings")]
    public List<string>? Warnings { get; set; }
}

public sealed class ActionError
{
    [JsonPropertyName("code")]
    public string? Code { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

public sealed class ActionInfo
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("resource_type")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("resource_id")]
    public string? ResourceId { get; set; }

    [JsonPropertyName("command")]
    public string? Command { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("progress")]
    public int Progress { get; set; }

    [JsonPropertyName("error")]
    public ActionError? Error { get; set; }
}

public sealed class ActionResponse
{
    [JsonPropertyName("action")]
    public ActionInfo Action { get; set; } = new();
}
