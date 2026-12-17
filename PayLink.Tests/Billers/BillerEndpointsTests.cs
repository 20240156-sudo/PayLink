
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

public class BillerEndpointsTests
{
    [Fact]
    public async Task Callback_Processed_Returns200()
    {
        await using var app = await CreateApp(exists: true);
        var response = await app.GetTestClient().PostAsJsonAsync(
            "/api/billers/topupnet/callback",
            new { reference = "PAY-1", status = "success", transactionId = "TN-1" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("processed", body.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task Callback_Duplicate_Returns200()
    {
        await using var app = await CreateApp(exists: true, previousStatus: "success");
        var response = await app.GetTestClient().PostAsJsonAsync(
            "/api/billers/topupnet/callback",
            new { reference = "PAY-1", status = "success", transactionId = "TN-1" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("duplicate_ignored", body.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task Callback_Conflict_Returns409()
    {
        await using var app = await CreateApp(exists: true, previousStatus: "failed");
        var response = await app.GetTestClient().PostAsJsonAsync(
            "/api/billers/topupnet/callback",
            new { reference = "PAY-1", status = "success", transactionId = "TN-1" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("conflict_flagged_for_support", body.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task Callback_UnknownReference_Returns404()
    {
        await using var app = await CreateApp(exists: false);
        var response = await app.GetTestClient().PostAsJsonAsync(
            "/api/billers/topupnet/callback",
            new { reference = "UNKNOWN", status = "success", transactionId = "TN-1" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("unknown_reference", body.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task Callback_InvalidStatus_Returns400()
    {
        await using var app = await CreateApp(exists: true);
        var response = await app.GetTestClient().PostAsJsonAsync(
            "/api/billers/topupnet/callback",
            new { reference = "PAY-1", status = "pending", transactionId = "TN-1" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_callback", body.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task PaymentStatus_KnownBiller_Returns200()
    {
        await using var app = await CreateApp(exists: true);
        var response = await app.GetTestClient().GetAsync(
            "/api/billers/ELECTROCO/payments/PAY-1/status");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("Confirmed", body.GetProperty("status").GetString());
        Assert.Equal("EC-123", body.GetProperty("billerReference").GetString());
    }

    [Fact]
    public async Task PaymentStatus_UnknownBiller_Returns404()
    {
        await using var app = await CreateApp(exists: true);
        var response = await app.GetTestClient().GetAsync(
            "/api/billers/UNKNOWN/payments/PAY-1/status");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("unknown_biller", body.GetProperty("error").GetString());
    }

    private static async Task<WebApplication> CreateApp(
        bool exists,
        string? previousStatus = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();

        builder.Services.AddLogging();

        builder.Services.AddSingleton<IPaymentLookup>(
            new FakePaymentLookup(exists));

        builder.Services.AddSingleton<IBillerCallbackLog>(
            new FakeCallbackLog(previousStatus));

        builder.Services.AddSingleton<IBillerOutcomeSink>(
            new FakeOutcomeSink());

        builder.Services.AddSingleton<TopUpNetCallbackHandler>();

        builder.Services.AddSingleton(
            new BillerAdapterFactory(
                new IBillerAdapter[] { new FakeAdapter() }));

        var app = builder.Build();
        app.MapBillerEndpoints();

        await app.StartAsync();
        return app;
    }

    private sealed class FakePaymentLookup(bool exists) : IPaymentLookup
    {
        public Task<bool> ExistsAsync(
            string paymentReference,
            CancellationToken ct = default)
            => Task.FromResult(exists);
    }

    private sealed class FakeCallbackLog(string? previousStatus)
        : IBillerCallbackLog
    {
        public bool TryRecord(
            string reference,
            string status,
            out string? previous)
        {
            previous = previousStatus;
            return previousStatus is null;
        }
    }

    private sealed class FakeOutcomeSink : IBillerOutcomeSink
    {
        public Task OnFinalResultAsync(
            string paymentReference,
            BillerResult result,
            CancellationToken ct = default)
            => Task.CompletedTask;
    }

    private sealed class FakeAdapter : IBillerAdapter
    {
        public string BillerCode => "ELECTROCO";

        public Task<BillerResult> PayAsync(
            BillerPaymentRequest request,
            CancellationToken ct = default)
            => Task.FromResult(
                new BillerResult(BillerResultStatus.Confirmed));

        public Task<BillerResult> CheckStatusAsync(
            string paymentReference,
            CancellationToken ct = default)
            => Task.FromResult(
                new BillerResult(
                    BillerResultStatus.Confirmed,
                    BillerReference: "EC-123"));
    }
}
