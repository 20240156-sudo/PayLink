using System.Net;
using System.Text.Json;
using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

public class ElectroCoAdapterTests
{
    private static ElectroCoAdapter Create(StubHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://electroco.test/") }, TimeSpan.FromSeconds(5));

    private static readonly BillerPaymentRequest Request = new("PAY-1", "METER-123", 350.00m);

    [Fact]
    public async Task Pay_WhenBillerAnswersPaid_ReturnsConfirmed()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"PAID","transactionId":"EC-77"}"""));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Confirmed, result.Status);
        Assert.Equal("EC-77", result.BillerReference);
    }

    [Fact]
    public async Task Pay_SendsMeterReferenceAndExactAmount()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"PAID","transactionId":"EC-77"}"""));

        await Create(handler).PayAsync(Request);

        using var doc = JsonDocument.Parse(handler.Calls[0].Body);
        Assert.Equal("METER-123", doc.RootElement.GetProperty("meterNumber").GetString());
        Assert.Equal("PAY-1", doc.RootElement.GetProperty("reference").GetString());
        Assert.Equal(350.00m, doc.RootElement.GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Pay_WhenBillerRefuses_ReturnsRefusedWithCodeAndReason()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"REFUSED","errorCode":"EC-100","message":"Invalid meter"}"""));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Refused, result.Status);
        Assert.Equal("EC-100", result.ErrorCode);
        Assert.Equal("Invalid meter", result.Reason);
    }

    [Fact]
    public async Task Pay_WhenBillerReturnsServerError_ReturnsTimeoutSoMoneyStaysHeld()
    {
        var handler = StubHandler.Returning(StubHandler.Json("{}", HttpStatusCode.InternalServerError));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Timeout, result.Status);
    }

    [Fact]
    public async Task CheckStatus_WhenBillerHasPaid_ReturnsConfirmed()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"PAID","transactionId":"EC-77"}"""));

        var result = await Create(handler).CheckStatusAsync("PAY-1");

        Assert.Equal(BillerResultStatus.Confirmed, result.Status);
    }
}
