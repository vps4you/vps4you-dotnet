using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Vps4You.Sdk;
using Xunit;

namespace Vps4You.Sdk.Tests;

public sealed class Vps4YouClientTests
{
    private static readonly string TestToken = "v4y_live_" + new string('d', 48);

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

        public StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = (req, _) => Task.FromResult(handler(req));
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return _handler(request, cancellationToken);
        }
    }

    private sealed class PassThroughHandler : DelegatingHandler
    {
        public PassThroughHandler(HttpMessageHandler inner) : base(inner)
        {
        }
    }

    private sealed class NonSeekableContent : HttpContent
    {
        private readonly byte[] _bytes;

        public NonSeekableContent(string json)
        {
            _bytes = Encoding.UTF8.GetBytes(json);
            Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            return stream.WriteAsync(_bytes, 0, _bytes.Length);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    [Fact]
    public void HttpsEnforcementAndBaseUrlNormalization()
    {
        var insecure = Assert.Throws<Vps4YouException>(() => new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            BaseUrl = "http://example.com/api/v2"
        }));
        Assert.Equal("insecure_transport", insecure.ErrorCode);

        var creds = Assert.Throws<Vps4YouException>(() => new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            BaseUrl = "https://user:pass@vps4you.hu/api/v2"
        }));
        Assert.Equal("invalid_config", creds.ErrorCode);

        var queryUrl = Assert.Throws<Vps4YouException>(() => new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            BaseUrl = "https://vps4you.hu/api/v2?foo=1"
        }));
        Assert.Equal("invalid_config", queryUrl.ErrorCode);

        var fragUrl = Assert.Throws<Vps4YouException>(() => new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            BaseUrl = "https://vps4you.hu/api/v2#frag"
        }));
        Assert.Equal("invalid_config", fragUrl.ErrorCode);

        using var autoRedirectSockets = new SocketsHttpHandler { AllowAutoRedirect = true };
        var socketsEx = Assert.Throws<Vps4YouException>(() => new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            HttpMessageHandler = autoRedirectSockets
        }));
        Assert.Equal("invalid_config", socketsEx.ErrorCode);

        using var autoRedirectClient = new HttpClientHandler { AllowAutoRedirect = true };
        using var wrapped = new PassThroughHandler(autoRedirectClient);
        var wrappedEx = Assert.Throws<Vps4YouException>(() => new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            HttpMessageHandler = wrapped
        }));
        Assert.Equal("invalid_config", wrappedEx.ErrorCode);

        using var localhost = new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            BaseUrl = "http://127.0.0.1:8080/api/v2/"
        });
        Assert.Equal("http://127.0.0.1:8080/api/v2", localhost.BaseUrl);

        using var optIn = new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            BaseUrl = "http://internal.test/api/v2/",
            AllowInsecureHttp = true
        });
        Assert.Equal("http://internal.test/api/v2", optIn.BaseUrl);
    }

    [Fact]
    public async Task TokenRedactionInOptionsClientAndExceptions()
    {
        var options = new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            BaseUrl = "https://vps4you.hu/api/v2",
            MaxRetries = 0,
            HttpMessageHandler = new StubHandler(_ =>
            {
                var r = JsonResponse(
                    HttpStatusCode.InternalServerError,
                    $"{{\"error\":{{\"code\":\"err_{TestToken}\",\"message\":\"echo {TestToken}\",\"details\":{{\"tok\":\"{TestToken}\"}}}},\"request_id\":\"req-cs-{TestToken}\"}}");
                r.Headers.TryAddWithoutValidation("X-Request-Id", $"hdr-{TestToken}");
                return r;
            })
        };
        Assert.DoesNotContain(TestToken, options.ToString(), StringComparison.Ordinal);

        using var client = new Vps4YouClient(options);
        Assert.DoesNotContain(TestToken, client.ToString(), StringComparison.Ordinal);

        var ex = await Assert.ThrowsAsync<ApiException>(() => client.Account.GetAsync());
        Assert.DoesNotContain(TestToken, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(TestToken, ex.ErrorCode, StringComparison.Ordinal);
        Assert.DoesNotContain(TestToken, ex.RequestId ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain(TestToken, ex.ToString(), StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", ex.Message, StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", ex.ErrorCode, StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", ex.RequestId ?? string.Empty, StringComparison.Ordinal);
        Assert.NotNull(ex.Details);
        Assert.Equal("[REDACTED]", ex.Details!.Value.GetProperty("tok").GetString());

        Assert.Throws<Vps4YouException>(() => new Vps4YouClient("   "));
        Assert.Throws<Vps4YouException>(() => new Vps4YouClient("bad token"));
    }

    [Fact]
    public async Task CrossOriginRedirectStripsAuthorizationAndBlocksUnsafeRedirects()
    {
        string? targetAuth = "unset";
        string? targetIdem = "unset";
        var handler = new StubHandler(req =>
        {
            string uri = req.RequestUri!.ToString();
            if (uri == "https://vps4you.hu/api/v2/account")
            {
                var r = new HttpResponseMessage(HttpStatusCode.Found);
                r.Headers.Location = new Uri("https://cdn.other.example/final");
                return r;
            }
            if (uri == "https://cdn.other.example/final")
            {
                targetAuth = req.Headers.Authorization?.ToString();
                targetIdem = req.Headers.Contains("Idempotency-Key") ? "present" : null;
                return JsonResponse(HttpStatusCode.OK, "{\"data\":{\"ok\":true}}");
            }
            if (uri == "https://vps4you.hu/api/v2/webhooks")
            {
                var r = new HttpResponseMessage(HttpStatusCode.TemporaryRedirect);
                r.Headers.Location = new Uri("https://cdn.other.example/steal");
                return r;
            }
            if (uri == "https://vps4you.hu/api/v2/downgrade")
            {
                var r = new HttpResponseMessage(HttpStatusCode.Found);
                r.Headers.Location = new Uri("http://vps4you.hu/api/v2/plain");
                return r;
            }
            if (uri == "https://vps4you.hu/api/v2/creds")
            {
                var r = new HttpResponseMessage(HttpStatusCode.Found);
                r.Headers.Location = new Uri("https://u:p@example.com/x");
                return r;
            }
            if (uri.StartsWith("https://vps4you.hu/api/v2/loop/", StringComparison.Ordinal))
            {
                int step = int.Parse(uri[(uri.LastIndexOf('/') + 1)..], System.Globalization.CultureInfo.InvariantCulture);
                var r = new HttpResponseMessage(HttpStatusCode.Found);
                r.Headers.Location = new Uri($"/api/v2/loop/{step + 1}", UriKind.Relative);
                return r;
            }
            return JsonResponse(HttpStatusCode.NotFound, "{\"error\":{\"code\":\"not_found\",\"message\":\"missing\"}}");
        });

        using var client = new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            MaxRetries = 0,
            HttpMessageHandler = handler
        });

        JsonElement acc = await client.Account.GetAsync(new RequestOptions { IdempotencyKey = "idem-redirect-1" });
        Assert.True(acc.GetProperty("data").GetProperty("ok").GetBoolean());
        Assert.Null(targetAuth);
        Assert.Null(targetIdem);

        var mutating = await Assert.ThrowsAsync<NetworkException>(() => client.Webhooks.CreateAsync(new { name = "hook" }));
        Assert.Equal("unsafe_redirect", mutating.ErrorCode);

        var downgrade = await Assert.ThrowsAsync<NetworkException>(() => client.RequestAsync("GET", "/downgrade"));
        Assert.Equal("unsafe_redirect", downgrade.ErrorCode);

        var creds = await Assert.ThrowsAsync<NetworkException>(() => client.RequestAsync("GET", "/creds"));
        Assert.Equal("unsafe_redirect", creds.ErrorCode);

        var loop = await Assert.ThrowsAsync<NetworkException>(() => client.RequestAsync("GET", "/loop/0"));
        Assert.Equal("too_many_redirects", loop.ErrorCode);
    }

    [Fact]
    public async Task BoundedResponseCapChecksContentLengthAndStreamedBody()
    {
        string big = "{\"data\":{\"blob\":\"" + new string('x', 256) + "\"}}";
        var handler = new StubHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/fixed", StringComparison.Ordinal))
            {
                return JsonResponse(HttpStatusCode.OK, big);
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new NonSeekableContent(big)
            };
        });

        using var client = new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            MaxResponseBytes = 64,
            MaxRetries = 0,
            HttpMessageHandler = handler
        });

        var fixedEx = await Assert.ThrowsAsync<ApiException>(() => client.RequestAsync("GET", "/fixed"));
        Assert.Equal("response_too_large", fixedEx.ErrorCode);

        var streamedEx = await Assert.ThrowsAsync<ApiException>(() => client.RequestAsync("GET", "/streamed"));
        Assert.Equal("response_too_large", streamedEx.ErrorCode);
    }

    [Fact]
    public async Task RetriesIdempotencyGateNoRetryRoutesAndRetryAfterCap()
    {
        int getCalls = 0;
        int postNoKeyCalls = 0;
        int postKeyCalls = 0;
        int tokenCalls = 0;
        string? seenKey = null;
        var delays = new List<TimeSpan>();
        DateTimeOffset futureDate = DateTimeOffset.UtcNow.AddSeconds(300);

        var handler = new StubHandler(req =>
        {
            string path = req.RequestUri!.AbsolutePath;
            if (path == "/api/v2/vps" && req.Method == HttpMethod.Get)
            {
                getCalls++;
                if (getCalls == 1)
                {
                    var r = JsonResponse(HttpStatusCode.TooManyRequests, "{\"error\":{\"code\":\"rl\",\"message\":\"rl\"}}");
                    r.Headers.TryAddWithoutValidation("Retry-After", "9999999999999999999999999");
                    return r;
                }
                if (getCalls == 2)
                {
                    var r = JsonResponse(HttpStatusCode.ServiceUnavailable, "{\"error\":{\"code\":\"down\",\"message\":\"down\"}}");
                    r.Headers.RetryAfter = new RetryConditionHeaderValue(futureDate);
                    return r;
                }
                return JsonResponse(HttpStatusCode.OK, "{\"data\":[{\"id\":7}],\"meta\":{\"page\":1,\"per_page\":25,\"total\":1,\"total_pages\":1}}");
            }
            if (path == "/api/v2/vps/5/power")
            {
                if (!req.Headers.TryGetValues("Idempotency-Key", out IEnumerable<string>? keys))
                {
                    postNoKeyCalls++;
                    return JsonResponse(HttpStatusCode.BadGateway, "{\"error\":{\"code\":\"gw\",\"message\":\"gw\"}}");
                }
                seenKey = keys.FirstOrDefault();
                postKeyCalls++;
                if (postKeyCalls == 1)
                {
                    return JsonResponse(HttpStatusCode.BadGateway, "{\"error\":{\"code\":\"gw\",\"message\":\"gw\"}}");
                }
                return JsonResponse(HttpStatusCode.Accepted, "{\"action\":{\"id\":\"act-cs\",\"status\":\"queued\",\"progress\":0}}");
            }
            if (path == "/api/v2/tokens" || path.EndsWith("tokens", StringComparison.Ordinal))
            {
                tokenCalls++;
                return JsonResponse(HttpStatusCode.ServiceUnavailable, "{\"error\":{\"code\":\"down\",\"message\":\"down\"}}");
            }
            return JsonResponse(HttpStatusCode.NotFound, "{\"error\":{\"code\":\"not_found\",\"message\":\"missing\"}}");
        });

        using var client = new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            MaxRetries = 3,
            HttpMessageHandler = handler,
            DelayAsync = (d, _) =>
            {
                delays.Add(d);
                return Task.CompletedTask;
            }
        });

        JsonElement list = await client.Vps.ListAsync(new ListOptions { PerPage = 25 });
        Assert.Equal(1, list.GetProperty("data").GetArrayLength());
        Assert.Equal(3, getCalls);
        Assert.Equal(2, delays.Count);
        Assert.Equal(TimeSpan.FromSeconds(60), delays[0]);
        Assert.Equal(TimeSpan.FromSeconds(60), delays[1]);

        await Assert.ThrowsAsync<ApiException>(() => client.Vps.PowerAsync(5, "reboot"));
        Assert.Equal(1, postNoKeyCalls);

        JsonElement power = await client.Vps.PowerAsync(5, "reboot", new RequestOptions { IdempotencyKey = "reboot-cs-key-1" });
        Assert.Equal(2, postKeyCalls);
        Assert.Equal("reboot-cs-key-1", seenKey);
        Assert.Equal("act-cs", power.GetProperty("action").GetProperty("id").GetString());

        await Assert.ThrowsAsync<ApiException>(() => client.Tokens.CreateAsync(
            new { name = "ci" },
            new RequestOptions { IdempotencyKey = "tok-cs-key-1" }));
        Assert.Equal(1, tokenCalls);

        foreach (string bypassPath in new[] { "/./tokens", "/v2/../tokens", "/%74okens" })
        {
            await Assert.ThrowsAsync<ApiException>(() => client.RequestAsync(
                "POST",
                bypassPath,
                null,
                new { name = "ci" },
                new RequestOptions { IdempotencyKey = "tok-cs-key-2" }));
        }
        Assert.Equal(4, tokenCalls);
    }

    [Fact]
    public async Task TypedExceptionMappingAndPublicHealthHeaderOmission()
    {
        string? healthAuth = "unset";
        var handler = new StubHandler(req =>
        {
            string path = req.RequestUri!.AbsolutePath;
            if (path == "/api/v2/health")
            {
                healthAuth = req.Headers.Authorization?.ToString();
                return JsonResponse(HttpStatusCode.OK, "{\"status\":\"ok\"}");
            }
            if (path == "/api/v2/s401") return JsonResponse(HttpStatusCode.Unauthorized, "{\"error\":{\"code\":\"unauth\",\"message\":\"bad\"}}");
            if (path == "/api/v2/s403") return JsonResponse(HttpStatusCode.Forbidden, "{\"error\":{\"code\":\"forbidden\",\"message\":\"no\"}}");
            if (path == "/api/v2/s404") return JsonResponse(HttpStatusCode.NotFound, "{\"error\":{\"code\":\"not_found\",\"message\":\"missing\"}}");
            if (path == "/api/v2/s409") return JsonResponse(HttpStatusCode.Conflict, "{\"error\":{\"code\":\"conflict\",\"message\":\"busy\"}}");
            if (path == "/api/v2/s400") return JsonResponse(HttpStatusCode.BadRequest, "{\"error\":{\"code\":\"bad_request\",\"message\":\"invalid\"}}");
            if (path == "/api/v2/s422") return JsonResponse(HttpStatusCode.UnprocessableEntity, "{\"error\":{\"code\":\"unprocessable\",\"message\":\"bad field\"}}");
            if (path == "/api/v2/s429")
            {
                var r = JsonResponse(HttpStatusCode.TooManyRequests, "{\"error\":{\"code\":\"rate_limit_exceeded\",\"message\":\"slow\"}}");
                r.Headers.TryAddWithoutValidation("Retry-After", "15");
                r.Headers.TryAddWithoutValidation("X-Request-Id", "req-rl-cs");
                return r;
            }
            if (path == "/api/v2/s204") return new HttpResponseMessage(HttpStatusCode.NoContent);
            return JsonResponse(HttpStatusCode.InternalServerError, "{\"error\":{\"code\":\"boom\",\"message\":\"fail\"}}");
        });

        using var client = new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            MaxRetries = 0,
            HttpMessageHandler = handler
        });

        JsonElement health = await client.Catalog.HealthAsync(new RequestOptions
        {
            Headers = new Dictionary<string, string> { ["Authorization"] = "Bearer leaked" }
        });
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Null(healthAuth);

        await Assert.ThrowsAsync<AuthenticationException>(() => client.RequestAsync("GET", "/s401"));
        await Assert.ThrowsAsync<AuthenticationException>(() => client.RequestAsync("GET", "/s403"));
        await Assert.ThrowsAsync<NotFoundException>(() => client.RequestAsync("GET", "/s404"));
        await Assert.ThrowsAsync<ConflictException>(() => client.RequestAsync("GET", "/s409"));
        await Assert.ThrowsAsync<ValidationException>(() => client.RequestAsync("GET", "/s400"));
        await Assert.ThrowsAsync<ValidationException>(() => client.RequestAsync("GET", "/s422"));
        var rl = await Assert.ThrowsAsync<RateLimitException>(() => client.RequestAsync("GET", "/s429"));
        Assert.Equal(TimeSpan.FromSeconds(15), rl.RetryAfter);
        Assert.Equal("req-rl-cs", rl.RequestId);
        await Assert.ThrowsAsync<ApiException>(() => client.RequestAsync("GET", "/s500"));
        JsonElement noContent = await client.RequestAsync("DELETE", "/s204");
        Assert.Equal(JsonValueKind.Object, noContent.ValueKind);
    }

    [Fact]
    public void PathSegmentAndIdempotencyKeyValidation()
    {
        Assert.Equal("bucket%20name~1", Vps4YouHttpClient.EncodeSegment("bucket name~1", "bucket"));
        Assert.Equal("42", Vps4YouHttpClient.EncodeSegment(42, "id"));

        string[] badSegments = { "", ".", "..", "a/b", "a\\b", "../admin", "%2e%2e", "..%2fadmin", "a\nb", "a%00b" };
        foreach (string bad in badSegments)
        {
            var ex = Assert.Throws<Vps4YouException>(() => Vps4YouHttpClient.EncodeSegment(bad, "seg"));
            Assert.Equal("invalid_parameter", ex.ErrorCode);
        }
        Assert.Throws<Vps4YouException>(() => Vps4YouHttpClient.EncodeSegment(null, "seg"));

        Assert.Equal("valid-key-1234", Vps4YouHttpClient.ValidateIdempotencyKey("valid-key-1234"));
        string[] badKeys = { "", "short", new string('a', 129), "has space key", "bad\r\ninject", "nonascii-\u00E9key" };
        foreach (string bad in badKeys)
        {
            var ex = Assert.Throws<Vps4YouException>(() => Vps4YouHttpClient.ValidateIdempotencyKey(bad));
            Assert.Equal("invalid_idempotency_key", ex.ErrorCode);
        }
    }

    [Fact]
    public async Task WaitForActionCancellationAndDisposalOwnership()
    {
        int polls = 0;
        var handler = new StubHandler(req =>
        {
            string path = req.RequestUri!.AbsolutePath;
            if (path == "/api/v2/actions/ok-1")
            {
                polls++;
                string status = polls >= 2 ? "completed" : "running";
                return JsonResponse(HttpStatusCode.OK, $"{{\"data\":{{\"id\":\"ok-1\",\"status\":\"{status}\",\"progress\":{(polls >= 2 ? 100 : 40)}}}}}");
            }
            if (path == "/api/v2/actions/fail-1")
            {
                return JsonResponse(HttpStatusCode.OK, "{\"data\":{\"id\":\"fail-1\",\"status\":\"failed\",\"error\":{\"code\":\"disk_full\",\"message\":\"No space\"}}}");
            }
            return JsonResponse(HttpStatusCode.OK, "{\"data\":{\"ok\":true}}");
        });

        using var externalHttp = new HttpClient(handler);
        var client = new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            HttpClient = externalHttp,
            DelayAsync = (_, _) => Task.CompletedTask
        });

        JsonElement done = await client.WaitForActionAsync("ok-1", TimeSpan.FromMilliseconds(10), TimeSpan.FromSeconds(5));
        Assert.Equal("completed", done.GetProperty("status").GetString());
        Assert.Equal(2, polls);

        var failed = await Assert.ThrowsAsync<Vps4YouException>(() =>
            client.WaitForActionAsync("fail-1", TimeSpan.FromMilliseconds(10), TimeSpan.FromSeconds(5)));
        Assert.Equal("disk_full", failed.ErrorCode);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.Account.GetAsync(cancellationToken: cts.Token));

        client.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.Account.GetAsync());

        // Externally provided HttpClient must NOT be disposed by Vps4YouClient.Dispose()
        using HttpResponseMessage stillUsable = await externalHttp.GetAsync("https://vps4you.hu/api/v2/account");
        Assert.Equal(HttpStatusCode.OK, stillUsable.StatusCode);
    }

    [Fact]
    public async Task FloatingIpsEndpointsUseExpectedRoutesAndMethods()
    {
        var calls = new List<string>();
        string lastBody = string.Empty;
        string? lastIdem = null;

        var handler = new StubHandler(async (req, ct) =>
        {
            string pathAndQuery = req.RequestUri!.PathAndQuery;
            calls.Add($"{req.Method.Method} {pathAndQuery}");
            lastBody = req.Content is not null ? await req.Content.ReadAsStringAsync(ct) : string.Empty;
            lastIdem = req.Headers.TryGetValues("Idempotency-Key", out IEnumerable<string>? keys) ? keys.FirstOrDefault() : null;

            if (req.Method == HttpMethod.Delete && pathAndQuery == "/api/v2/floating-ips/9")
            {
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            if (req.Method == HttpMethod.Delete && pathAndQuery == "/api/v2/floating-ips/10")
            {
                return JsonResponse(HttpStatusCode.OK, "{\"deleted\":true,\"quarantined\":true,\"warning\":\"IP entered quarantine\"}");
            }
            if (pathAndQuery.EndsWith("/assign", StringComparison.Ordinal))
            {
                return JsonResponse(HttpStatusCode.OK, "{\"data\":{\"id\":9,\"target_service_id\":123},\"unchanged\":false}");
            }
            if (pathAndQuery.EndsWith("/unassign", StringComparison.Ordinal)
                || pathAndQuery.EndsWith("/renew", StringComparison.Ordinal))
            {
                return JsonResponse(HttpStatusCode.Accepted, "{\"action\":{\"id\":\"act-fip\",\"status\":\"queued\"}}");
            }
            return JsonResponse(HttpStatusCode.OK, "{\"data\":{\"id\":9,\"ip\":\"198.51.100.10\"}}");
        });

        using var client = new Vps4YouClient(new Vps4YouClientOptions
        {
            ApiKey = TestToken,
            MaxRetries = 0,
            HttpMessageHandler = handler
        });

        await client.FloatingIps.ListAsync(new ListOptions { Page = 1, PerPage = 10 });
        await client.FloatingIps.CreateAsync(new { label = "prod-ha" }, new RequestOptions { IdempotencyKey = "fip-create-key-1" });
        Assert.Equal("fip-create-key-1", lastIdem);
        await client.FloatingIps.GetAsync(9);
        await client.FloatingIps.UpdateAsync(9, new { label = "prod-ha-2" }, new RequestOptions { IdempotencyKey = "fip-update-key-1" });
        JsonElement assigned = await client.FloatingIps.AssignAsync(9, new { target_service_id = 123 }, new RequestOptions { IdempotencyKey = "fip-assign-key-1" });
        Assert.Contains("\"target_service_id\":123", lastBody, StringComparison.Ordinal);
        Assert.False(assigned.GetProperty("unchanged").GetBoolean());
        await client.FloatingIps.UnassignAsync(9, new RequestOptions { IdempotencyKey = "fip-unassign-1" });
        await client.FloatingIps.RenewAsync(9, new { months = 1 }, new RequestOptions { IdempotencyKey = "fip-renew-key-1" });
        JsonElement del204 = await client.FloatingIps.DeleteAsync(9);
        Assert.Equal(JsonValueKind.Object, del204.ValueKind);
        JsonElement delQuarantined = await client.FloatingIps.DeleteAsync(10);
        Assert.True(delQuarantined.GetProperty("quarantined").GetBoolean());
        Assert.Equal("IP entered quarantine", delQuarantined.GetProperty("warning").GetString());

        Assert.Equal(new[]
        {
            "GET /api/v2/floating-ips?page=1&per_page=10",
            "POST /api/v2/floating-ips",
            "GET /api/v2/floating-ips/9",
            "PATCH /api/v2/floating-ips/9",
            "POST /api/v2/floating-ips/9/assign",
            "POST /api/v2/floating-ips/9/unassign",
            "POST /api/v2/floating-ips/9/renew",
            "DELETE /api/v2/floating-ips/9",
            "DELETE /api/v2/floating-ips/10"
        }, calls);
    }
}
