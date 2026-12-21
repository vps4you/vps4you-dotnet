using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Vps4You.Sdk;

internal sealed class Vps4YouHttpClient : IDisposable
{
    private const int MaxRedirects = 5;
    private const int ReadBufferSize = 8192;

    private static readonly HashSet<int> RetryableStatuses = new() { 429, 502, 503, 504 };
    private static readonly HashSet<int> RedirectStatuses = new() { 301, 302, 303, 307, 308 };
    private static readonly HashSet<string> IdempotentMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "GET", "HEAD", "OPTIONS", "PUT", "DELETE"
    };
    private static readonly HashSet<string> LocalhostHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "localhost", "127.0.0.1", "::1"
    };
    private static readonly HashSet<string> SensitiveCrossOriginHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization", "Proxy-Authorization", "Cookie", "Idempotency-Key"
    };
    private static readonly Regex WebhookItemPath = new(@"^/webhooks/[^/]+$", RegexOptions.Compiled);
    private static readonly Regex OrgInvitationsPath = new(@"^/(?:organizations|orgs)/[^/]+/invitations$", RegexOptions.Compiled);

    private readonly string _apiKey;
    private readonly string _baseOrigin;
    private readonly bool _allowInsecureHttp;
    private readonly TimeSpan _timeout;
    private readonly int _maxRetries;
    private readonly TimeSpan _maxRetryAfter;
    private readonly int _maxResponseBytes;
    private readonly string _userAgent;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private readonly Func<TimeSpan, CancellationToken, Task> _delayAsync;
    private bool _disposed;

    public string BaseUrl { get; }

    public Vps4YouHttpClient(Vps4YouClientOptions options)
    {
        if (options is null)
        {
            throw new Vps4YouException("options is required.", errorCode: "invalid_config");
        }

        string trimmedKey = (options.ApiKey ?? string.Empty).Trim();
        if (trimmedKey.Length == 0)
        {
            throw new Vps4YouException("ApiKey is required.", errorCode: "invalid_config");
        }
        if (HasControlOrWhitespace(trimmedKey))
        {
            throw new Vps4YouException("ApiKey contains invalid characters.", errorCode: "invalid_config");
        }
        _apiKey = trimmedKey;

        _allowInsecureHttp = options.AllowInsecureHttp;
        (BaseUrl, _baseOrigin) = ValidateBaseUrl(options.BaseUrl, options.AllowInsecureHttp);

        if (options.Timeout <= TimeSpan.Zero)
        {
            throw new Vps4YouException("Timeout must be a positive duration.", errorCode: "invalid_config");
        }
        _timeout = options.Timeout;

        _maxRetries = Math.Clamp(options.MaxRetries, 0, Vps4YouClientOptions.HardMaxRetries);

        TimeSpan requestedRetryAfter = options.MaxRetryAfter < TimeSpan.Zero ? TimeSpan.Zero : options.MaxRetryAfter;
        _maxRetryAfter = requestedRetryAfter > Vps4YouClientOptions.DefaultMaxRetryAfter
            ? Vps4YouClientOptions.DefaultMaxRetryAfter
            : requestedRetryAfter;

        if (options.MaxResponseBytes < 1)
        {
            throw new Vps4YouException("MaxResponseBytes must be positive.", errorCode: "invalid_config");
        }
        _maxResponseBytes = options.MaxResponseBytes;

        if (options.UserAgent is not null && HasControlChar(options.UserAgent))
        {
            throw new Vps4YouException("UserAgent must not contain control characters.", errorCode: "invalid_config");
        }
        _userAgent = !string.IsNullOrWhiteSpace(options.UserAgent)
            ? options.UserAgent.Trim()
            : $"vps4you-dotnet/{Vps4YouClientOptions.SdkVersion}";

        if (options.HttpClient is not null)
        {
            // NOTE: .NET HttpClient does not expose its inner HttpMessageHandler for inspection.
            // Callers supplying a custom HttpClient MUST configure AllowAutoRedirect = false on
            // its handler so SDK manual redirect security checks (cross-origin header stripping,
            // HTTPS downgrade blocking, non-GET/HEAD rejection) are enforced. Prefer
            // Vps4YouClientOptions.HttpMessageHandler when possible, as it is validated automatically.
            _httpClient = options.HttpClient;
            _ownsHttpClient = false;
        }
        else if (options.HttpMessageHandler is not null)
        {
            ValidateHandler(options.HttpMessageHandler);
            _httpClient = new HttpClient(options.HttpMessageHandler, disposeHandler: false)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            _ownsHttpClient = true;
        }
        else
        {
            var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                ConnectTimeout = _timeout
            };
            _httpClient = new HttpClient(handler, disposeHandler: true)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            _ownsHttpClient = true;
        }

        _delayAsync = options.DelayAsync ?? Task.Delay;
    }

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        return _delayAsync(delay, cancellationToken);
    }

    public string Redact(string? value)
    {
        return Redactor.RedactString(value, _apiKey);
    }

    private static void ValidateHandler(HttpMessageHandler rootHandler)
    {
        var visited = new HashSet<HttpMessageHandler>(ReferenceEqualityComparer.Instance);
        HttpMessageHandler? current = rootHandler;
        while (current is not null && visited.Add(current))
        {
            if (current is SocketsHttpHandler socketsHandler && socketsHandler.AllowAutoRedirect)
            {
                throw new Vps4YouException(
                    "Custom HttpMessageHandler must configure AllowAutoRedirect = false.",
                    errorCode: "invalid_config");
            }
            if (current is HttpClientHandler clientHandler && clientHandler.AllowAutoRedirect)
            {
                throw new Vps4YouException(
                    "Custom HttpMessageHandler must configure AllowAutoRedirect = false.",
                    errorCode: "invalid_config");
            }
            current = current is DelegatingHandler delegating ? delegating.InnerHandler : null;
        }
    }

    public static (string NormalizedUrl, string Origin) ValidateBaseUrl(string? rawUrl, bool allowInsecureHttp)
    {
        if (string.IsNullOrEmpty(rawUrl) || HasControlOrWhitespace(rawUrl))
        {
            throw new Vps4YouException("Invalid BaseUrl.", errorCode: "invalid_config");
        }
        if (rawUrl.Contains('?') || rawUrl.Contains('#'))
        {
            throw new Vps4YouException("BaseUrl must not contain query parameters or fragments.", errorCode: "invalid_config");
        }
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri? uri) || string.IsNullOrEmpty(uri.Scheme) || string.IsNullOrEmpty(uri.Host))
        {
            throw new Vps4YouException("Invalid BaseUrl.", errorCode: "invalid_config");
        }
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new Vps4YouException("BaseUrl must not contain embedded credentials.", errorCode: "invalid_config");
        }

        string scheme = uri.Scheme.ToLowerInvariant();
        if (scheme == "http")
        {
            if (!allowInsecureHttp && !IsLocalhost(uri.Host))
            {
                throw new Vps4YouException(
                    "HTTPS is required for BaseUrl. Set AllowInsecureHttp = true only for local testing.",
                    errorCode: "insecure_transport");
            }
        }
        else if (scheme != "https")
        {
            throw new Vps4YouException(
                "BaseUrl must use https:// (or http:// for localhost).",
                errorCode: "invalid_config");
        }

        string path = uri.AbsolutePath.TrimEnd('/');
        string normalized = $"{scheme}://{uri.Authority}{path}";
        return (normalized, OriginKey(uri));
    }

    public static string EncodeSegment(object? value, string label = "path segment")
    {
        if (value is null)
        {
            throw new Vps4YouException($"Invalid {label}.", errorCode: "invalid_parameter");
        }
        string raw = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        if (raw.Length == 0 || HasForbiddenSegmentChars(raw))
        {
            throw new Vps4YouException($"Invalid {label}.", errorCode: "invalid_parameter");
        }

        string check = raw;
        for (int i = 0; i < 3; i++)
        {
            string decoded = Uri.UnescapeDataString(check);
            if (decoded == check)
            {
                break;
            }
            if (HasForbiddenSegmentChars(decoded))
            {
                throw new Vps4YouException($"Invalid {label}.", errorCode: "invalid_parameter");
            }
            check = decoded;
        }

        return Uri.EscapeDataString(raw);
    }

    public static string ValidateIdempotencyKey(string? key)
    {
        if (string.IsNullOrEmpty(key) || key.Length < 8 || key.Length > 128)
        {
            throw new Vps4YouException(
                "Idempotency-Key must be 8 to 128 printable ASCII characters without whitespace.",
                errorCode: "invalid_idempotency_key");
        }
        foreach (char c in key)
        {
            if (c < 0x21 || c > 0x7E)
            {
                throw new Vps4YouException(
                    "Idempotency-Key must be 8 to 128 printable ASCII characters without whitespace.",
                    errorCode: "invalid_idempotency_key");
            }
        }
        return key;
    }

    public static TimeSpan? ParseRetryAfterDelay(HttpResponseHeaders headers, TimeSpan maxWait)
    {
        TimeSpan? raw = ParseRetryAfterValue(headers);
        if (!raw.HasValue)
        {
            return null;
        }
        TimeSpan value = raw.Value;
        if (value < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }
        return value > maxWait ? maxWait : value;
    }

    public static TimeSpan? ParseRetryAfterValue(HttpResponseHeaders headers)
    {
        RetryConditionHeaderValue? ra = headers.RetryAfter;
        if (ra is not null)
        {
            if (ra.Delta.HasValue)
            {
                return ra.Delta.Value < TimeSpan.Zero ? TimeSpan.Zero : ra.Delta.Value;
            }
            if (ra.Date.HasValue)
            {
                TimeSpan delta = ra.Date.Value - DateTimeOffset.UtcNow;
                return delta <= TimeSpan.Zero ? TimeSpan.Zero : TimeSpan.FromSeconds(Math.Ceiling(delta.TotalSeconds));
            }
        }

        if (headers.TryGetValues("Retry-After", out IEnumerable<string>? values))
        {
            string? first = values.FirstOrDefault()?.Trim();
            if (!string.IsNullOrEmpty(first))
            {
                if (IsAsciiDigits(first))
                {
                    if (long.TryParse(first, NumberStyles.None, CultureInfo.InvariantCulture, out long secs))
                    {
                        return secs > 86_400_000L ? TimeSpan.FromSeconds(86_400_000L) : TimeSpan.FromSeconds(secs);
                    }
                    // All ASCII digits overflowing Int64: clamp to a huge duration so ParseRetryAfterDelay caps it to maxWait.
                    return TimeSpan.FromSeconds(86_400_000L);
                }
                if (DateTimeOffset.TryParse(first, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset dt))
                {
                    TimeSpan delta = dt - DateTimeOffset.UtcNow;
                    return delta <= TimeSpan.Zero ? TimeSpan.Zero : TimeSpan.FromSeconds(Math.Ceiling(delta.TotalSeconds));
                }
            }
        }

        return null;
    }

    public async Task<JsonElement> SendJsonAsync(
        string method,
        string path,
        IDictionary<string, string>? query = null,
        object? body = null,
        RequestOptions? options = null,
        bool sendAuth = true,
        CancellationToken cancellationToken = default)
    {
        RawResponse response = await SendCoreAsync(method, path, query, body, options, sendAuth, cancellationToken)
            .ConfigureAwait(false);
        if (response.StatusCode == 204 || string.IsNullOrWhiteSpace(response.Body))
        {
            return EmptyJsonObject();
        }
        try
        {
            using var doc = JsonDocument.Parse(response.Body);
            return doc.RootElement.Clone();
        }
        catch (JsonException ex)
        {
            throw new ApiException(
                "Failed to decode API JSON response.",
                response.StatusCode,
                "decode_error",
                response.RequestId,
                innerException: ex);
        }
    }

    public async Task<string> SendTextAsync(
        string method,
        string path,
        IDictionary<string, string>? query = null,
        object? body = null,
        RequestOptions? options = null,
        bool sendAuth = true,
        CancellationToken cancellationToken = default)
    {
        RawResponse response = await SendCoreAsync(method, path, query, body, options, sendAuth, cancellationToken)
            .ConfigureAwait(false);
        return response.StatusCode == 204 ? string.Empty : response.Body;
    }

    public async Task SendVoidAsync(
        string method,
        string path,
        IDictionary<string, string>? query = null,
        object? body = null,
        RequestOptions? options = null,
        bool sendAuth = true,
        CancellationToken cancellationToken = default)
    {
        await SendCoreAsync(method, path, query, body, options, sendAuth, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<RawResponse> SendCoreAsync(
        string method,
        string path,
        IDictionary<string, string>? query,
        object? body,
        RequestOptions? options,
        bool sendAuth,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        string upperMethod = method.ToUpperInvariant();
        string cleanPath = path.StartsWith('/') ? path : "/" + path;

        var reqHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Accept"] = "application/json",
            ["User-Agent"] = _userAgent
        };

        var mergedQuery = new Dictionary<string, string>(StringComparer.Ordinal);
        if (query is not null)
        {
            foreach (KeyValuePair<string, string> pair in query)
            {
                if (!string.IsNullOrEmpty(pair.Key) && pair.Value is not null)
                {
                    mergedQuery[pair.Key] = pair.Value;
                }
            }
        }

        string? idempotencyKey = null;
        TimeSpan requestTimeout = _timeout;
        if (options is not null)
        {
            if (options.DryRun)
            {
                mergedQuery["dry_run"] = "true";
            }
            if (options.Timeout.HasValue)
            {
                if (options.Timeout.Value <= TimeSpan.Zero)
                {
                    throw new Vps4YouException("Timeout must be a positive duration.", errorCode: "invalid_config");
                }
                requestTimeout = options.Timeout.Value;
            }
            if (options.Headers is not null)
            {
                foreach (KeyValuePair<string, string> header in options.Headers)
                {
                    if (header.Key is null || header.Value is null)
                    {
                        continue;
                    }
                    if (HasControlChar(header.Key) || HasControlChar(header.Value))
                    {
                        throw new Vps4YouException("Invalid HTTP header characters.", errorCode: "invalid_header");
                    }
                    if (header.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (header.Key.Equals("Idempotency-Key", StringComparison.OrdinalIgnoreCase))
                    {
                        idempotencyKey = ValidateIdempotencyKey(header.Value);
                        continue;
                    }
                    if (header.Key.Equals("Host", StringComparison.OrdinalIgnoreCase)
                        || header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)
                        || header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    reqHeaders[header.Key] = header.Value;
                }
            }
            if (options.IdempotencyKey is not null)
            {
                idempotencyKey = ValidateIdempotencyKey(options.IdempotencyKey);
            }
        }

        if (idempotencyKey is not null)
        {
            reqHeaders["Idempotency-Key"] = idempotencyKey;
        }

        string? payload = null;
        if (body is not null)
        {
            try
            {
                payload = JsonSerializer.Serialize(body);
            }
            catch (NotSupportedException ex)
            {
                throw new Vps4YouException("Failed to serialize request JSON.", errorCode: "encode_error", innerException: ex);
            }
            catch (JsonException ex)
            {
                throw new Vps4YouException("Failed to serialize request JSON.", errorCode: "encode_error", innerException: ex);
            }
        }

        string url = BuildUrl(cleanPath, mergedQuery);
        int allowedRetries = CanRetry(upperMethod, cleanPath, idempotencyKey) ? _maxRetries : 0;

        for (int attempt = 0; attempt <= allowedRetries; attempt++)
        {
            bool willRetry = attempt < allowedRetries;
            RawResponse response = await SendWithSafeRedirectsAsync(
                upperMethod,
                url,
                reqHeaders,
                payload,
                sendAuth,
                requestTimeout,
                willRetry,
                cancellationToken).ConfigureAwait(false);

            if (RetryableStatuses.Contains(response.StatusCode) && willRetry)
            {
                TimeSpan wait = response.RetryAfterDelay ?? ComputeBackoff(attempt);
                await _delayAsync(wait, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (response.StatusCode >= 400)
            {
                ThrowApiError(response);
            }

            return response;
        }

        throw new NetworkException("Request failed after exhausting retries.", "retries_exhausted");
    }

    private async Task<RawResponse> SendWithSafeRedirectsAsync(
        string initialMethod,
        string initialUrl,
        Dictionary<string, string> initialHeaders,
        string? initialPayload,
        bool initialSendAuth,
        TimeSpan requestTimeout,
        bool skipBodyOnRetryable,
        CancellationToken cancellationToken)
    {
        string currentMethod = initialMethod;
        var currentUri = new Uri(initialUrl, UriKind.Absolute);
        var currentHeaders = new Dictionary<string, string>(initialHeaders, StringComparer.OrdinalIgnoreCase);
        string? currentPayload = initialPayload;
        bool sendAuthForHop = initialSendAuth;

        for (int redirects = 0; redirects <= MaxRedirects; redirects++)
        {
            using var request = new HttpRequestMessage(new HttpMethod(currentMethod), currentUri);
            foreach (KeyValuePair<string, string> header in currentHeaders)
            {
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
            if (sendAuthForHop)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            }
            if (currentPayload is not null && currentMethod != "GET" && currentMethod != "HEAD")
            {
                request.Content = new StringContent(currentPayload, Encoding.UTF8, "application/json");
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(requestTimeout);

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException ex)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                throw new NetworkException("Request timed out.", "timeout", ex);
            }
            catch (HttpRequestException ex)
            {
                throw new NetworkException(
                    Redactor.RedactString("Network error: " + ex.Message, _apiKey),
                    "network_error",
                    ex);
            }

            using (response)
            {
                int status = (int)response.StatusCode;
                if (RedirectStatuses.Contains(status) && response.Headers.Location is not null)
                {
                    string locationRaw = response.Headers.Location.OriginalString;
                    if (string.IsNullOrEmpty(locationRaw))
                    {
                        // Fall through as regular response when Location is empty
                    }
                    else
                    {
                        if (HasControlChar(locationRaw))
                        {
                            throw new NetworkException("Invalid redirect location header.", "unsafe_redirect");
                        }
                        if (redirects == MaxRedirects)
                        {
                            throw new NetworkException("Too many HTTP redirects.", "too_many_redirects");
                        }
                        Uri nextUri;
                        try
                        {
                            nextUri = response.Headers.Location.IsAbsoluteUri
                                ? response.Headers.Location
                                : new Uri(currentUri, response.Headers.Location);
                        }
                        catch (UriFormatException ex)
                        {
                            throw new NetworkException("Invalid redirect target URL.", "unsafe_redirect", ex);
                        }

                        string nextScheme = nextUri.Scheme.ToLowerInvariant();
                        if (nextScheme != "https" && nextScheme != "http")
                        {
                            throw new NetworkException("Unsupported redirect protocol.", "unsafe_redirect");
                        }
                        if (currentUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) && nextScheme == "http")
                        {
                            throw new NetworkException("Refusing insecure HTTPS-to-HTTP redirect.", "unsafe_redirect");
                        }
                        if (nextScheme == "http" && !_allowInsecureHttp && !IsLocalhost(nextUri.Host))
                        {
                            throw new NetworkException("Refusing insecure redirect to non-localhost HTTP host.", "unsafe_redirect");
                        }
                        if (!string.IsNullOrEmpty(nextUri.UserInfo))
                        {
                            throw new NetworkException("Refusing redirect URL containing embedded credentials.", "unsafe_redirect");
                        }

                        if ((status == 303 && currentMethod != "HEAD")
                            || ((status == 301 || status == 302) && currentMethod == "POST"))
                        {
                            currentMethod = "GET";
                            currentPayload = null;
                            currentHeaders.Remove("Content-Type");
                            currentHeaders.Remove("Content-Length");
                        }

                        if (!OriginKey(nextUri).Equals(_baseOrigin, StringComparison.Ordinal))
                        {
                            if (currentMethod != "GET" && currentMethod != "HEAD")
                            {
                                throw new NetworkException(
                                    "Refusing cross-origin redirect for non-GET/HEAD request.",
                                    "unsafe_redirect");
                            }
                            sendAuthForHop = false;
                            foreach (string sensitive in SensitiveCrossOriginHeaders)
                            {
                                currentHeaders.Remove(sensitive);
                            }
                        }

                        currentUri = nextUri;
                        continue;
                    }
                }

                string? rawRequestId = GetFirstHeader(response.Headers, "X-Request-Id");
                string? requestId = rawRequestId is null ? null : Redactor.RedactString(rawRequestId, _apiKey);
                TimeSpan? retryAfterValue = ParseRetryAfterValue(response.Headers);
                TimeSpan? retryAfterDelay = ParseRetryAfterDelay(response.Headers, _maxRetryAfter);

                if (status == 204 || (skipBodyOnRetryable && RetryableStatuses.Contains(status)))
                {
                    return new RawResponse(status, string.Empty, requestId, retryAfterValue, retryAfterDelay);
                }

                string bodyText = await ReadBoundedAsync(response, _maxResponseBytes, status, requestId, timeoutCts.Token, cancellationToken)
                    .ConfigureAwait(false);
                return new RawResponse(status, bodyText, requestId, retryAfterValue, retryAfterDelay);
            }
        }

        throw new NetworkException("Too many HTTP redirects.", "too_many_redirects");
    }

    private void ThrowApiError(RawResponse response)
    {
        string code = "api_error";
        string message = $"API request failed with status {response.StatusCode}.";
        JsonElement? details = null;
        string? bodyRequestId = response.RequestId;

        if (!string.IsNullOrEmpty(response.Body))
        {
            try
            {
                using var doc = JsonDocument.Parse(response.Body);
                JsonElement root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (root.TryGetProperty("error", out JsonElement errEl) && errEl.ValueKind == JsonValueKind.Object)
                    {
                        if (errEl.TryGetProperty("code", out JsonElement codeEl) && codeEl.ValueKind == JsonValueKind.String)
                        {
                            string? c = codeEl.GetString();
                            if (!string.IsNullOrEmpty(c))
                            {
                                code = Redactor.RedactString(c, _apiKey);
                            }
                        }
                        if (errEl.TryGetProperty("message", out JsonElement msgEl) && msgEl.ValueKind == JsonValueKind.String)
                        {
                            string? m = msgEl.GetString();
                            if (!string.IsNullOrEmpty(m))
                            {
                                message = Redactor.RedactString(m, _apiKey);
                            }
                        }
                        if (errEl.TryGetProperty("details", out JsonElement detailsEl) && detailsEl.ValueKind != JsonValueKind.Null)
                        {
                            details = Redactor.RedactElement(detailsEl, _apiKey);
                        }
                    }
                    if (root.TryGetProperty("request_id", out JsonElement reqIdEl) && reqIdEl.ValueKind == JsonValueKind.String)
                    {
                        string? rid = reqIdEl.GetString();
                        if (!string.IsNullOrEmpty(rid))
                        {
                            bodyRequestId = Redactor.RedactString(rid, _apiKey);
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Keep safe generic error message without leaking raw server body
            }
        }

        throw Vps4YouException.FromStatus(
            response.StatusCode,
            message,
            code,
            bodyRequestId,
            details,
            response.RetryAfterValue);
    }

    private async Task<string> ReadBoundedAsync(
        HttpResponseMessage response,
        int maxBytes,
        int status,
        string? requestId,
        CancellationToken timeoutToken,
        CancellationToken callerToken)
    {
        long? contentLength = response.Content.Headers.ContentLength;
        if (contentLength.HasValue && contentLength.Value > maxBytes)
        {
            throw new ApiException(
                $"Response body exceeded maximum allowed size of {maxBytes} bytes.",
                status,
                "response_too_large",
                requestId);
        }

        try
        {
            using Stream stream = await response.Content.ReadAsStreamAsync(timeoutToken).ConfigureAwait(false);
            using var output = new MemoryStream();
            byte[] buffer = new byte[ReadBufferSize];
            int total = 0;
            while (true)
            {
                int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), timeoutToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }
                if (read > maxBytes - total)
                {
                    throw new ApiException(
                        $"Response body exceeded maximum allowed size of {maxBytes} bytes.",
                        status,
                        "response_too_large",
                        requestId);
                }
                output.Write(buffer, 0, read);
                total += read;
            }
            return Encoding.UTF8.GetString(output.GetBuffer(), 0, total);
        }
        catch (OperationCanceledException ex)
        {
            if (callerToken.IsCancellationRequested)
            {
                throw;
            }
            throw new NetworkException("Timed out reading response body.", "timeout", ex);
        }
        catch (IOException ex)
        {
            throw new NetworkException(
                Redactor.RedactString("Failed to read response body: " + ex.Message, _apiKey),
                "network_error",
                ex);
        }
    }

    private string BuildUrl(string path, Dictionary<string, string> query)
    {
        if (query.Count == 0)
        {
            return BaseUrl + path;
        }
        var sb = new StringBuilder(BaseUrl);
        sb.Append(path).Append('?');
        bool first = true;
        foreach (KeyValuePair<string, string> pair in query)
        {
            if (!first)
            {
                sb.Append('&');
            }
            first = false;
            sb.Append(Uri.EscapeDataString(pair.Key));
            sb.Append('=');
            sb.Append(Uri.EscapeDataString(pair.Value));
        }
        return sb.ToString();
    }

    private TimeSpan ComputeBackoff(int attempt)
    {
        int shift = Math.Min(attempt, 10);
        double baseMs = 500.0 * (1 << shift);
        double jitterMs = Random.Shared.Next(0, 150);
        double totalMs = Math.Min(baseMs + jitterMs, _maxRetryAfter.TotalMilliseconds);
        return TimeSpan.FromMilliseconds(totalMs);
    }

    private static bool CanRetry(string method, string path, string? idempotencyKey)
    {
        if (IsNoRetryRoute(method, path))
        {
            return false;
        }
        return IdempotentMethods.Contains(method) || idempotencyKey is not null;
    }

    private static bool IsNoRetryRoute(string method, string path)
    {
        string clean = path;
        int qIdx = clean.IndexOf('?');
        if (qIdx >= 0)
        {
            clean = clean[..qIdx];
        }
        int hIdx = clean.IndexOf('#');
        if (hIdx >= 0)
        {
            clean = clean[..hIdx];
        }
        for (int i = 0; i < 3; i++)
        {
            string decoded = Uri.UnescapeDataString(clean);
            if (decoded == clean)
            {
                break;
            }
            clean = decoded;
        }
        clean = NormalizePath(clean);
        if (method == "POST" && (clean == "/tokens" || clean == "/webhooks"))
        {
            return true;
        }
        if (method == "POST" && OrgInvitationsPath.IsMatch(clean))
        {
            return true;
        }
        return method == "PATCH" && WebhookItemPath.IsMatch(clean);
    }

    private static string NormalizePath(string path)
    {
        string[] parts = path.Replace('\\', '/').Split('/');
        var segments = new List<string>(parts.Length);
        foreach (string part in parts)
        {
            if (part.Length == 0 || part == ".")
            {
                continue;
            }
            if (part == "..")
            {
                if (segments.Count > 0)
                {
                    segments.RemoveAt(segments.Count - 1);
                }
                continue;
            }
            segments.Add(part);
        }
        return segments.Count == 0 ? "/" : "/" + string.Join('/', segments);
    }

    private static JsonElement EmptyJsonObject()
    {
        using var doc = JsonDocument.Parse("{}");
        return doc.RootElement.Clone();
    }

    private static string? GetFirstHeader(HttpResponseHeaders headers, string name)
    {
        return headers.TryGetValues(name, out IEnumerable<string>? vals) ? vals.FirstOrDefault() : null;
    }

    private static bool HasControlOrWhitespace(string s)
    {
        foreach (char c in s)
        {
            if (c <= 0x20 || c == 0x7F || char.IsWhiteSpace(c))
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasControlChar(string s)
    {
        foreach (char c in s)
        {
            if (c < 0x20 || c == 0x7F)
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasForbiddenSegmentChars(string raw)
    {
        if (raw == "." || raw == "..")
        {
            return true;
        }
        foreach (char c in raw)
        {
            if (c < 0x20 || c == 0x7F || c == '/' || c == '\\')
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsLocalhost(string host)
    {
        string h = host.Trim('[', ']');
        return LocalhostHosts.Contains(h);
    }

    private static string OriginKey(Uri uri)
    {
        return $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}:{uri.Port}";
    }

    private static bool IsAsciiDigits(string s)
    {
        if (s.Length == 0)
        {
            return false;
        }
        foreach (char c in s)
        {
            if (c < '0' || c > '9')
            {
                return false;
            }
        }
        return true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private sealed record RawResponse(
        int StatusCode,
        string Body,
        string? RequestId,
        TimeSpan? RetryAfterValue,
        TimeSpan? RetryAfterDelay);
}
