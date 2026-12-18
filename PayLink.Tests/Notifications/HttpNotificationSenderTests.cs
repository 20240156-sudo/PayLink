using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PayLink.API.Notifications;

namespace PayLink.Tests.Notifications;

public class HttpNotificationSenderTests
{
    [Fact]
    public async Task SendAsync_PostsPayloadAndBearerTokenToConfiguredProvider()
    {
        HttpRequestMessage? captured = null;
        string? body = null;
        var handler = new StubHandler(async request =>
        {
            captured = request;
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        });
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Notifications:Providers:SMS:Endpoint"] = "https://provider.example.test/send",
                ["Notifications:Providers:SMS:ApiKey"] = "test-key"
            }).Build();
        var sender = new HttpNotificationSender(
            "SMS", client, configuration, NullLogger<HttpNotificationSender>.Instance);

        await sender.SendAsync("01012345678", "Payment P-1 completed.");

        Assert.NotNull(captured);
        Assert.Equal(HttpMethod.Post, captured!.Method);
        Assert.Equal("Bearer", captured.Headers.Authorization!.Scheme);
        Assert.Equal("test-key", captured.Headers.Authorization.Parameter);
        using var json = JsonDocument.Parse(body!);
        Assert.Equal("01012345678", json.RootElement.GetProperty("to").GetString());
        Assert.Equal("Payment P-1 completed.", json.RootElement.GetProperty("message").GetString());
        Assert.Equal("SMS", json.RootElement.GetProperty("channel").GetString());
    }

    [Fact]
    public async Task SendAsync_RejectsMissingProviderEndpointInsteadOfReportingSuccess()
    {
        using var client = new HttpClient(new StubHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));
        var configuration = new ConfigurationBuilder().Build();
        var sender = new HttpNotificationSender(
            "Push", client, configuration, NullLogger<HttpNotificationSender>.Instance);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => sender.SendAsync("device-token", "Payment completed."));
    }

    [Fact]
    public async Task SendAsync_PropagatesProviderFailureForRetryHandling()
    {
        using var client = new HttpClient(new StubHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Notifications:Providers:Push:Endpoint"] = "https://provider.example.test/send"
            }).Build();
        var sender = new HttpNotificationSender(
            "Push", client, configuration, NullLogger<HttpNotificationSender>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => sender.SendAsync("device-token", "Payment completed."));
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
    }
}
