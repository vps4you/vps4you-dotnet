using System.Globalization;
using System.Text.Json;

namespace Vps4You.Sdk;

public sealed class AccountResource
{
    private readonly Vps4YouHttpClient _http;
    internal AccountResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> GetAsync(RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/account", null, null, options, sendAuth: true, cancellationToken);
}

public sealed class CatalogResource
{
    private readonly Vps4YouHttpClient _http;
    internal CatalogResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> HealthAsync(RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/health", null, null, options, sendAuth: false, cancellationToken);

    public Task<string> OpenApiAsync(RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        _http.SendTextAsync("GET", "/openapi.yaml", null, null, options, sendAuth: false, cancellationToken);

    public Task<JsonElement> PackagesAsync(
        string? type = null,
        string? subtype = null,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> query = listOptions?.ToQueryDictionary() ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(type)) query["type"] = type;
        if (!string.IsNullOrEmpty(subtype)) query["subtype"] = subtype;
        return _http.SendJsonAsync("GET", "/packages", query, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> TemplatesAsync(
        int? packageId = null,
        int? serviceId = null,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> query = listOptions?.ToQueryDictionary() ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (packageId.HasValue && packageId.Value > 0) query["package_id"] = packageId.Value.ToString(CultureInfo.InvariantCulture);
        if (serviceId.HasValue && serviceId.Value > 0) query["service_id"] = serviceId.Value.ToString(CultureInfo.InvariantCulture);
        return _http.SendJsonAsync("GET", "/templates", query, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class BillingResource
{
    private readonly Vps4YouHttpClient _http;
    internal BillingResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> BalanceAsync(
        string? currency = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var query = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(currency)) query["currency"] = currency;
        return _http.SendJsonAsync("GET", "/billing/balance", query, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> InvoicesAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/billing/invoices", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> TransactionsAsync(
        string? currency = null,
        int? serviceId = null,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> query = listOptions?.ToQueryDictionary() ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(currency)) query["currency"] = currency;
        if (serviceId.HasValue && serviceId.Value > 0) query["service_id"] = serviceId.Value.ToString(CultureInfo.InvariantCulture);
        return _http.SendJsonAsync("GET", "/billing/transactions", query, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> GetProtectionAsync(
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/billing/protection", null, null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> UpdateProtectionAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("PATCH", "/billing/protection", null, body, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> ListAutoRenewalAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/billing/auto-renewal", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> SetAutoRenewalAsync(
        object serviceId,
        object? body = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(serviceId, "serviceId");
        return _http.SendJsonAsync("PUT", $"/billing/auto-renewal/{seg}", null, body ?? new Dictionary<string, object>(), options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> DeleteAutoRenewalAsync(
        object serviceId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(serviceId, "serviceId");
        return _http.SendJsonAsync("DELETE", $"/billing/auto-renewal/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> ListAlertsAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/billing/alerts", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);
}

public sealed class ActionsResource
{
    private readonly Vps4YouHttpClient _http;
    internal ActionsResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        string? status = null,
        string? resourceType = null,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> query = listOptions?.ToQueryDictionary() ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(status)) query["status"] = status;
        if (!string.IsNullOrEmpty(resourceType)) query["resource_type"] = resourceType;
        return _http.SendJsonAsync("GET", "/actions", query, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> GetAsync(
        string actionId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(actionId, "actionId");
        return _http.SendJsonAsync("GET", $"/actions/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class VpsResource
{
    private readonly Vps4YouHttpClient _http;
    internal VpsResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/vps", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> GetAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        return _http.SendJsonAsync("GET", $"/vps/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> QuoteAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/vps/quote", null, body, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> CreateAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/vps", null, body, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> UpdateAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        return _http.SendJsonAsync("PATCH", $"/vps/{seg}", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> DeleteAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        return _http.SendJsonAsync("DELETE", $"/vps/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> PowerAsync(
        object id,
        string command,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        var body = new Dictionary<string, object?> { ["command"] = command };
        if (options?.DryRun == true)
        {
            body["dry_run"] = true;
        }
        return _http.SendJsonAsync("POST", $"/vps/{seg}/power", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> ReinstallAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        return _http.SendJsonAsync("POST", $"/vps/{seg}/reinstall", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> MetricsAsync(
        object id,
        string? timeframe = null,
        string? cf = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        var query = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(timeframe)) query["timeframe"] = timeframe;
        if (!string.IsNullOrEmpty(cf)) query["cf"] = cf;
        return _http.SendJsonAsync("GET", $"/vps/{seg}/metrics", query, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> IpsAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        return _http.SendJsonAsync("GET", $"/vps/{seg}/ips", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> GetFirewallAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        return _http.SendJsonAsync("GET", $"/vps/{seg}/firewall", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> SetFirewallAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        return _http.SendJsonAsync("PUT", $"/vps/{seg}/firewall", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task DeleteFirewallAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        return _http.SendVoidAsync("DELETE", $"/vps/{seg}/firewall", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> DdosLogsAsync(
        object id,
        int? days = null,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        Dictionary<string, string> query = listOptions?.ToQueryDictionary() ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (days.HasValue && days.Value > 0) query["days"] = days.Value.ToString(CultureInfo.InvariantCulture);
        return _http.SendJsonAsync("GET", $"/vps/{seg}/ddos-logs", query, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> ListIsoAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        return _http.SendJsonAsync("GET", $"/vps/{seg}/iso", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> MountIsoAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        return _http.SendJsonAsync("POST", $"/vps/{seg}/iso", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task UnmountIsoAsync(
        object id,
        int? uploadId = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpsId");
        var query = new Dictionary<string, string>(StringComparer.Ordinal);
        if (uploadId.HasValue && uploadId.Value > 0) query["upload_id"] = uploadId.Value.ToString(CultureInfo.InvariantCulture);
        return _http.SendVoidAsync("DELETE", $"/vps/{seg}/iso", query, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class DomainsResource
{
    private readonly Vps4YouHttpClient _http;
    internal DomainsResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/domains", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> CheckAsync(
        string domain,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/domains/check", null, new { domain }, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> GetAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "domainId");
        return _http.SendJsonAsync("GET", $"/domains/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> GetNameserversAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "domainId");
        return _http.SendJsonAsync("GET", $"/domains/{seg}/nameservers", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> UpdateNameserversAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "domainId");
        return _http.SendJsonAsync("PUT", $"/domains/{seg}/nameservers", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> GetDnssecAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "domainId");
        return _http.SendJsonAsync("GET", $"/domains/{seg}/dnssec", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> GetAuthcodeAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "domainId");
        return _http.SendJsonAsync("GET", $"/domains/{seg}/authcode", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class DnsResource
{
    private readonly Vps4YouHttpClient _http;
    internal DnsResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        object domainId,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string dSeg = Vps4YouHttpClient.EncodeSegment(domainId, "domainId");
        return _http.SendJsonAsync("GET", $"/domains/{dSeg}/dns", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> CreateAsync(
        object domainId,
        object record,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string dSeg = Vps4YouHttpClient.EncodeSegment(domainId, "domainId");
        return _http.SendJsonAsync("POST", $"/domains/{dSeg}/dns", null, record, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> UpdateAsync(
        object domainId,
        object recordId,
        object record,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string dSeg = Vps4YouHttpClient.EncodeSegment(domainId, "domainId");
        string rSeg = Vps4YouHttpClient.EncodeSegment(recordId, "recordId");
        return _http.SendJsonAsync("PATCH", $"/domains/{dSeg}/dns/{rSeg}", null, record, options, sendAuth: true, cancellationToken);
    }

    public Task DeleteAsync(
        object domainId,
        object recordId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string dSeg = Vps4YouHttpClient.EncodeSegment(domainId, "domainId");
        string rSeg = Vps4YouHttpClient.EncodeSegment(recordId, "recordId");
        return _http.SendVoidAsync("DELETE", $"/domains/{dSeg}/dns/{rSeg}", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class WebResource
{
    private readonly Vps4YouHttpClient _http;
    internal WebResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/web", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> GetAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "webId");
        return _http.SendJsonAsync("GET", $"/web/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> AppsCatalogAsync(
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/web/apps/catalog", null, null, options, sendAuth: true, cancellationToken);
}

public sealed class S3Resource
{
    private readonly Vps4YouHttpClient _http;
    internal S3Resource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/s3", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> ListBucketsAsync(
        object id,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "s3Id");
        return _http.SendJsonAsync("GET", $"/s3/{seg}/buckets", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> CreateBucketAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "s3Id");
        return _http.SendJsonAsync("POST", $"/s3/{seg}/buckets", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task DeleteBucketAsync(
        object id,
        string bucket,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "s3Id");
        string bSeg = Vps4YouHttpClient.EncodeSegment(bucket, "bucket");
        return _http.SendVoidAsync("DELETE", $"/s3/{seg}/buckets/{bSeg}", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class VpnResource
{
    private readonly Vps4YouHttpClient _http;
    internal VpnResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/vpn", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> GetAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "vpnId");
        return _http.SendJsonAsync("GET", $"/vpn/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class SshKeysResource
{
    private readonly Vps4YouHttpClient _http;
    internal SshKeysResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/ssh-keys", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> CreateAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/ssh-keys", null, body, options, sendAuth: true, cancellationToken);

    public Task DeleteAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "sshKeyId");
        return _http.SendVoidAsync("DELETE", $"/ssh-keys/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> SetDefaultAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "sshKeyId");
        return _http.SendJsonAsync("POST", $"/ssh-keys/{seg}/default", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class CloudInitResource
{
    private readonly Vps4YouHttpClient _http;
    internal CloudInitResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/cloud-init-profiles", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> CreateAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/cloud-init-profiles", null, body, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> UpdateAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "profileId");
        return _http.SendJsonAsync("PATCH", $"/cloud-init-profiles/{seg}", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task DeleteAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "profileId");
        return _http.SendVoidAsync("DELETE", $"/cloud-init-profiles/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class WebhooksResource
{
    private readonly Vps4YouHttpClient _http;
    internal WebhooksResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/webhooks", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> CreateAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/webhooks", null, body, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> UpdateAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "webhookId");
        return _http.SendJsonAsync("PATCH", $"/webhooks/{seg}", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task DeleteAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "webhookId");
        return _http.SendVoidAsync("DELETE", $"/webhooks/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> TestAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "webhookId");
        return _http.SendJsonAsync("POST", $"/webhooks/{seg}/test", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> DeliveriesAsync(
        object id,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "webhookId");
        return _http.SendJsonAsync("GET", $"/webhooks/{seg}/deliveries", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class TokensResource
{
    private readonly Vps4YouHttpClient _http;
    internal TokensResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        bool? includeRevoked = null,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> query = listOptions?.ToQueryDictionary() ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (includeRevoked.HasValue) query["include_revoked"] = includeRevoked.Value ? "true" : "false";
        return _http.SendJsonAsync("GET", "/tokens", query, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> CreateAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/tokens", null, body, options, sendAuth: true, cancellationToken);

    public Task RevokeAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "tokenId");
        return _http.SendVoidAsync("DELETE", $"/tokens/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class AuditResource
{
    private readonly Vps4YouHttpClient _http;
    internal AuditResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        IDictionary<string, string>? filters = null,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> query = listOptions?.ToQueryDictionary() ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (filters is not null)
        {
            foreach (KeyValuePair<string, string> pair in filters)
            {
                if (!string.IsNullOrEmpty(pair.Key) && !string.IsNullOrEmpty(pair.Value))
                {
                    query[pair.Key] = pair.Value;
                }
            }
        }
        return _http.SendJsonAsync("GET", "/audit-log", query, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class OrganizationsResource
{
    private readonly Vps4YouHttpClient _http;
    internal OrganizationsResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/organizations", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> GetAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "orgId");
        return _http.SendJsonAsync("GET", $"/organizations/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> CreateAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/organizations", null, body, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> UpdateAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "orgId");
        return _http.SendJsonAsync("PATCH", $"/organizations/{seg}", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task DeleteAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "orgId");
        return _http.SendVoidAsync("DELETE", $"/organizations/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> ListMembersAsync(
        object id,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "orgId");
        return _http.SendJsonAsync("GET", $"/organizations/{seg}/members", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> UpdateMemberAsync(
        object id,
        object memberId,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "orgId");
        string mSeg = Vps4YouHttpClient.EncodeSegment(memberId, "memberId");
        return _http.SendJsonAsync("PATCH", $"/organizations/{seg}/members/{mSeg}", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task RemoveMemberAsync(
        object id,
        object memberId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "orgId");
        string mSeg = Vps4YouHttpClient.EncodeSegment(memberId, "memberId");
        return _http.SendVoidAsync("DELETE", $"/organizations/{seg}/members/{mSeg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> ListInvitationsAsync(
        object id,
        bool? pendingOnly = null,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "orgId");
        Dictionary<string, string> query = listOptions?.ToQueryDictionary() ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (pendingOnly.HasValue) query["pending_only"] = pendingOnly.Value ? "true" : "false";
        return _http.SendJsonAsync("GET", $"/organizations/{seg}/invitations", query, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> CreateInvitationAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "orgId");
        return _http.SendJsonAsync("POST", $"/organizations/{seg}/invitations", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task DeleteInvitationAsync(
        object id,
        object inviteId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "orgId");
        string iSeg = Vps4YouHttpClient.EncodeSegment(inviteId, "inviteId");
        return _http.SendVoidAsync("DELETE", $"/organizations/{seg}/invitations/{iSeg}", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class ProjectsResource
{
    private readonly Vps4YouHttpClient _http;
    internal ProjectsResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        int? orgId = null,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> query = listOptions?.ToQueryDictionary() ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (orgId.HasValue && orgId.Value > 0) query["org_id"] = orgId.Value.ToString(CultureInfo.InvariantCulture);
        return _http.SendJsonAsync("GET", "/projects", query, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> GetAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "projectId");
        return _http.SendJsonAsync("GET", $"/projects/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> CreateAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/projects", null, body, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> UpdateAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "projectId");
        return _http.SendJsonAsync("PATCH", $"/projects/{seg}", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task DeleteAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "projectId");
        return _http.SendVoidAsync("DELETE", $"/projects/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> ListResourcesAsync(
        object id,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "projectId");
        return _http.SendJsonAsync("GET", $"/projects/{seg}/resources", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> AssignResourceAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "projectId");
        return _http.SendJsonAsync("POST", $"/projects/{seg}/resources", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task RemoveResourceAsync(
        object id,
        object serviceId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "projectId");
        string sSeg = Vps4YouHttpClient.EncodeSegment(serviceId, "serviceId");
        return _http.SendVoidAsync("DELETE", $"/projects/{seg}/resources/{sSeg}", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class SnapshotsResource
{
    private readonly Vps4YouHttpClient _http;
    internal SnapshotsResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        int? vpsId = null,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> query = listOptions?.ToQueryDictionary() ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (vpsId.HasValue && vpsId.Value > 0) query["vps_id"] = vpsId.Value.ToString(CultureInfo.InvariantCulture);
        return _http.SendJsonAsync("GET", "/snapshots", query, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> ListForVpsAsync(
        object vpsId,
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(vpsId, "vpsId");
        return _http.SendJsonAsync("GET", $"/vps/{seg}/snapshots", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> GetAsync(
        object vpsId,
        object snapshotId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string vSeg = Vps4YouHttpClient.EncodeSegment(vpsId, "vpsId");
        string sSeg = Vps4YouHttpClient.EncodeSegment(snapshotId, "snapshotId");
        return _http.SendJsonAsync("GET", $"/vps/{vSeg}/snapshots/{sSeg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> CreateAsync(
        object vpsId,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(vpsId, "vpsId");
        return _http.SendJsonAsync("POST", $"/vps/{seg}/snapshots", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> RestoreAsync(
        object vpsId,
        object snapshotId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string vSeg = Vps4YouHttpClient.EncodeSegment(vpsId, "vpsId");
        string sSeg = Vps4YouHttpClient.EncodeSegment(snapshotId, "snapshotId");
        return _http.SendJsonAsync("POST", $"/vps/{vSeg}/snapshots/{sSeg}/restore", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task DeleteAsync(
        object vpsId,
        object snapshotId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string vSeg = Vps4YouHttpClient.EncodeSegment(vpsId, "vpsId");
        string sSeg = Vps4YouHttpClient.EncodeSegment(snapshotId, "snapshotId");
        return _http.SendVoidAsync("DELETE", $"/vps/{vSeg}/snapshots/{sSeg}", null, null, options, sendAuth: true, cancellationToken);
    }
}

public sealed class GoldenImagesResource
{
    private readonly Vps4YouHttpClient _http;
    internal GoldenImagesResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/golden-images", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> GetAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "imageId");
        return _http.SendJsonAsync("GET", $"/golden-images/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> CreateAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/golden-images", null, body, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> UpdateAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "imageId");
        return _http.SendJsonAsync("PATCH", $"/golden-images/{seg}", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task DeleteAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "imageId");
        return _http.SendVoidAsync("DELETE", $"/golden-images/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> DeployAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "imageId");
        return _http.SendJsonAsync("POST", $"/golden-images/{seg}/deploy", null, body, options, sendAuth: true, cancellationToken);
    }
}

/// <summary>
/// Resource client for Wave 2C Floating IPs (<c>/floating-ips</c>).
/// </summary>
public sealed class FloatingIpsResource
{
    private readonly Vps4YouHttpClient _http;
    internal FloatingIpsResource(Vps4YouHttpClient http) => _http = http;

    public Task<JsonElement> ListAsync(
        ListOptions? listOptions = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("GET", "/floating-ips", listOptions?.ToQueryDictionary(), null, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> CreateAsync(
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _http.SendJsonAsync("POST", "/floating-ips", null, body, options, sendAuth: true, cancellationToken);

    public Task<JsonElement> GetAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "floatingIpId");
        return _http.SendJsonAsync("GET", $"/floating-ips/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> UpdateAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "floatingIpId");
        return _http.SendJsonAsync("PATCH", $"/floating-ips/{seg}", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> DeleteAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "floatingIpId");
        return _http.SendJsonAsync("DELETE", $"/floating-ips/{seg}", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> AssignAsync(
        object id,
        object body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "floatingIpId");
        return _http.SendJsonAsync("POST", $"/floating-ips/{seg}/assign", null, body, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> UnassignAsync(
        object id,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "floatingIpId");
        return _http.SendJsonAsync("POST", $"/floating-ips/{seg}/unassign", null, null, options, sendAuth: true, cancellationToken);
    }

    public Task<JsonElement> RenewAsync(
        object id,
        object? body = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        string seg = Vps4YouHttpClient.EncodeSegment(id, "floatingIpId");
        return _http.SendJsonAsync("POST", $"/floating-ips/{seg}/renew", null, body, options, sendAuth: true, cancellationToken);
    }
}
