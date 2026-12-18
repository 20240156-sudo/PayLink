using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

public class ElectroCoAdapterTests
{
    private const string Secret = "test-secret";

    private static ElectroCoAdapter Create(StubHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://electroco.test/") }, TimeSpan.FromSeconds(5), Secret);

    private static readonly BillerPaymentRequest Request = new("PAY-1", "METER-123", 350.00m);

    private static string ExpectedSignature(string data) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes(data))).ToLowerInvariant();

    [Fact]
    public async Task Pay_WhenBillerAnswersPaid_ReturnsConfirmed()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"PAID","transaction_id":"EC-77"}"""));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Confirmed, result.Status);
        Assert.Equal("EC-77", result.BillerReference);
    }

    [Fact]
    public async Task Pay_UsesV2FieldNames()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"PAID","transaction_id":"EC-77"}"""));

        await Create(handler).PayAsync(Request);

        using var doc = JsonDocument.Parse(handler.Calls[0].Body);
        Assert.Equal("METER-123", doc.RootElement.GetProperty("meter_no").GetString());
        Assert.Equal("PAY-1", doc.RootElement.GetProperty("payment_ref").GetString());
    }

    [Theory]
    [InlineData("350.00", 35000)]
    [InlineData("0.01", 1)]
    [InlineData("120.505", 12051)]   // half-up
    public async Task Pay_SendsAmountInPiasters(string pounds, long expectedPiasters)
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"PAID","transaction_id":"EC-77"}"""));

        await Create(handler).PayAsync(new BillerPaymentRequest("PAY-1", "METER-123", decimal.Parse(pounds, System.Globalization.CultureInfo.InvariantCulture)));

        using var doc = JsonDocument.Parse(handler.Calls[0].Body);
        Assert.Equal(expectedPiasters, doc.RootElement.GetProperty("amount_piasters").GetInt64());
    }

    [Fact]
    public async Task Pay_SignsTheBodyWithHmacSha256()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"PAID","transaction_id":"EC-77"}"""));

        await Create(handler).PayAsync(Request);

        var (message, body) = handler.Calls[0];
        Assert.Equal(ExpectedSignature(body), message.Headers.GetValues("X-Signature").Single());
    }

    [Fact]
    public async Task Pay_WhenSignatureIsInvalid_ReturnsRefusedInsteadOfTimeout()
    {
        var handler = StubHandler.Returning(
            StubHandler.Json(
                """{"status":"REFUSED","error_code":"EC2-401","message":"Invalid signature"}""",
                HttpStatusCode.Unauthorized));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Refused, result.Status);
        Assert.Equal("EC2-401", result.ErrorCode);
        Assert.Equal("Invalid signature", result.Reason);
    }

    [Fact]
    public async Task Pay_WhenBillerRefuses_ReturnsRefusedWithCodeAndReason()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"REFUSED","error_code":"EC-100","message":"Invalid meter"}"""));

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
    public async Task CheckStatus_SignsTheReference_AndReturnsConfirmedWhenPaid()
    {
        var handler = StubHandler.Returning(StubHandler.Json("""{"status":"PAID","transaction_id":"EC-77"}"""));

        var result = await Create(handler).CheckStatusAsync("PAY-1");

        Assert.Equal(BillerResultStatus.Confirmed, result.Status);
        Assert.Equal(ExpectedSignature("PAY-1"), handler.Calls[0].Request.Headers.GetValues("X-Signature").Single());
    }
    [Fact]
    public async Task Pay_WhenBillerReturnsMalformedJson_ReturnsTimeout()
    {
        var handler = StubHandler.Returning(StubHandler.Json("{invalid json"));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Timeout, result.Status);
        Assert.Equal("Biller returned an unreadable response", result.Reason);
    }
}
