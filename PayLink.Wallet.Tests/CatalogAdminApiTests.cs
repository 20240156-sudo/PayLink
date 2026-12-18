using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PayLink.Wallet.Tests;

public sealed class CatalogDbFactAttribute : FactAttribute
{
    public CatalogDbFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ConnectionStrings__Default")))
            Skip = "ConnectionStrings__Default is not set";
    }
}

public sealed class AdminApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("Admin:ApiKey", "test-admin-key");
}

public class CatalogAdminApiTests : IClassFixture<AdminApiFactory>
{
    private const string AdminKey = "test-admin-key";
    private const string BillersUrl = "/api/admin/catalog/billers";
    private readonly HttpClient _client;

    public CatalogAdminApiTests(AdminApiFactory factory) => _client = factory.CreateClient();

    private static string NewCode() => "T" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null, string? key = AdminKey)
    {
        using var request = new HttpRequestMessage(method, url);
        if (key is not null) request.Headers.Add("X-Admin-Key", key);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    private async Task<Guid> CreateBillerAsync()
    {
        var created = await SendAsync(HttpMethod.Post, BillersUrl, new { code = NewCode(), name = "Test biller", protocolType = "REST" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await ReadAsync(created)).GetProperty("id").GetGuid();
    }

    [CatalogDbFact]
    public async Task AdminCall_WithoutKey_Returns401()
    {
        var response = await SendAsync(HttpMethod.Post, BillersUrl, new { code = NewCode(), name = "X", protocolType = "REST" }, key: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [CatalogDbFact]
    public async Task AdminCall_WithWrongKey_Returns403()
    {
        var response = await SendAsync(HttpMethod.Post, BillersUrl, new { code = NewCode(), name = "X", protocolType = "REST" }, key: "wrong-key");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [CatalogDbFact]
    public async Task CreateBiller_CanBeReadBack_AndDuplicateCodeIsRejected()
    {
        var code = NewCode();
        var created = await SendAsync(HttpMethod.Post, BillersUrl, new { code, name = "Test biller", protocolType = "REST" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ReadAsync(created)).GetProperty("id").GetGuid();

        var fetched = await _client.GetAsync($"/api/catalog/billers/{id}");
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);

        var duplicate = await SendAsync(HttpMethod.Post, BillersUrl, new { code, name = "Other", protocolType = "REST" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        await SendAsync(HttpMethod.Post, $"{BillersUrl}/{id}/disable");
    }

    [CatalogDbFact]
    public async Task DisabledBiller_IsHiddenFromTheDefaultList_ButShownWhenAsked()
    {
        var id = await CreateBillerAsync();

        var disabled = await SendAsync(HttpMethod.Post, $"{BillersUrl}/{id}/disable");
        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);

        var normal = await ReadAsync(await _client.GetAsync("/api/catalog/billers"));
        Assert.DoesNotContain(normal.EnumerateArray(), e => e.GetProperty("id").GetGuid() == id);

        var all = await ReadAsync(await _client.GetAsync("/api/catalog/billers?includeInactive=true"));
        Assert.Contains(all.EnumerateArray(), e => e.GetProperty("id").GetGuid() == id);
    }

    [CatalogDbFact]
    public async Task CreateService_StoresRequiredFields_AndRejectsBadAmounts()
    {
        var billerId = await CreateBillerAsync();
        var servicesUrl = $"{BillersUrl}/{billerId}/services";

        var created = await SendAsync(HttpMethod.Post, servicesUrl, new
        {
            name = "Test internet",
            category = "Internet",
            supportsInquiry = false,
            minAmount = 5m,
            maxAmount = 500m,
            requiredFields = new[] { "landlineNumber" }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var body = await ReadAsync(created);
        Assert.Equal("landlineNumber", body.GetProperty("requiredFields")[0].GetString());

        var serviceId = body.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/catalog/services/{serviceId}")).StatusCode);

        var badAmounts = await SendAsync(HttpMethod.Post, servicesUrl, new
        {
            name = "Bad",
            category = "Internet",
            supportsInquiry = false,
            minAmount = 100m,
            maxAmount = 10m,
            requiredFields = new[] { "landlineNumber" }
        });
        Assert.Equal(HttpStatusCode.BadRequest, badAmounts.StatusCode);

        await SendAsync(HttpMethod.Post, $"{BillersUrl}/{billerId}/disable");
    }
}