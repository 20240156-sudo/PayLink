using System.Text.Json;
using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

public class TopUpNetAdapterTests
{
    private const string CallbackUrl = "http://paylink.test/api/billers/topupnet/callback";

    private static TopUpNetAdapter Create(StubHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://topupnet.test/") }, TimeSpan.FromSeconds(5), CallbackUrl);

    private static readonly BillerPaymentRequest Request = new("PAY-3", "01012345678", 50m);

    [Fact]
    public async Task Pay_WhenBillerAnswersAccepted_ReturnsAcceptedNotConfirmed()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"accepted","transactionId":"TN-1"}""", System.Net.HttpStatusCode.Accepted));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Accepted, result.Status);
    }

    [Fact]
    public async Task Pay_SendsCallbackUrlAndPhone()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"accepted","transactionId":"TN-1"}"""));

        await Create(handler).PayAsync(Request);

        using var doc = JsonDocument.Parse(handler.Calls[0].Body);
        Assert.Equal(CallbackUrl, doc.RootElement.GetProperty("callbackUrl").GetString());
        Assert.Equal("01012345678", doc.RootElement.GetProperty("phone").GetString());
    }

    [Fact]
    public async Task CheckStatus_WhenBillerSaysSuccess_ReturnsConfirmed()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"success","transactionId":"TN-1"}"""));

        var result = await Create(handler).CheckStatusAsync("PAY-3");

        Assert.Equal(BillerResultStatus.Confirmed, result.Status);
    }

    [Fact]
    public async Task CheckStatus_WhenBillerSaysFailed_ReturnsRefused()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"failed"}"""));

        var result = await Create(handler).CheckStatusAsync("PAY-3");

        Assert.Equal(BillerResultStatus.Refused, result.Status);
    }
}
