
using System.Net;
using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

public class AquaCoAdapterTests
{
    private static AquaCoAdapter Create(StubHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://aquaco.test/") }, TimeSpan.FromSeconds(5));

    private static readonly BillerPaymentRequest Request = new("PAY-2", "SUB-1", 120.5m);

    [Fact]
    public async Task Pay_WhenBillerAnswersOk_ReturnsConfirmed()
    {
        var handler = StubHandler.Returning(StubHandler.Xml("<PayResponse><Result>OK</Result><TxnId>AQ-9</TxnId></PayResponse>"));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Confirmed, result.Status);
        Assert.Equal("AQ-9", result.BillerReference);
    }

    [Fact]
    public async Task Pay_SendsXmlWithSubscriberAmountAndReference()
    {
        var handler = StubHandler.Returning(StubHandler.Xml("<PayResponse><Result>OK</Result><TxnId>AQ-9</TxnId></PayResponse>"));

        await Create(handler).PayAsync(Request);

        var body = handler.Calls[0].Body;
        Assert.Contains("<SubscriberNo>SUB-1</SubscriberNo>", body);
        Assert.Contains("<Amount>120.50</Amount>", body);
        Assert.Contains("<Ref>PAY-2</Ref>", body);
    }

    [Fact]
    public async Task Pay_WhenBillerRefusesWithCode_ReturnsRefusedWithClearReason()
    {
        var handler = StubHandler.Returning(StubHandler.Xml("<PayResponse><Result>ERR</Result><Code>AQ-101</Code></PayResponse>"));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Refused, result.Status);
        Assert.Equal("AQ-101", result.ErrorCode);
        Assert.Contains("bill amount", result.Reason);
    }

    [Fact]
    public async Task Pay_WhenResponseIsNotXml_ReturnsTimeout()
    {
        var handler = StubHandler.Returning(StubHandler.Xml("not xml at all"));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Timeout, result.Status);
    }

    [Fact]
    public async Task Pay_WhenSubscriberNotFound_ReturnsSpecificReason()
    {
        var handler = StubHandler.Returning(
            StubHandler.Xml("<PayResponse><Result>ERR</Result><Code>AQ-102</Code></PayResponse>"));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Refused, result.Status);
        Assert.Equal("AQ-102", result.ErrorCode);
        Assert.Contains("subscriber number", result.Reason);
    }

    [Fact]
    public async Task Pay_WhenErrorCodeIsUnknown_ReturnsDefaultReason()
    {
        var handler = StubHandler.Returning(
            StubHandler.Xml("<PayResponse><Result>ERR</Result><Code>AQ-999</Code></PayResponse>"));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Refused, result.Status);
        Assert.Equal("AQ-999", result.ErrorCode);
        Assert.Equal("AquaCo refused the payment.", result.Reason);
    }

    [Fact]
    public async Task Pay_WhenResultIsUnknown_ReturnsTimeout()
    {
        var handler = StubHandler.Returning(
            StubHandler.Xml("<PayResponse><Result>PENDING</Result></PayResponse>"));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Timeout, result.Status);
        Assert.Equal("Unrecognised biller response", result.Reason);
    }

    [Fact]
    public async Task Pay_WhenResultElementIsMissing_ReturnsTimeout()
    {
        var handler = StubHandler.Returning(
            StubHandler.Xml("<PayResponse><TxnId>AQ-9</TxnId></PayResponse>"));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Timeout, result.Status);
    }

    [Fact]
    public async Task Pay_WhenHttpResponseIsNotSuccessful_ReturnsTimeout()
    {
        var handler = StubHandler.Returning(
            StubHandler.Xml("<PayResponse><Result>OK</Result></PayResponse>", HttpStatusCode.ServiceUnavailable));

        var result = await Create(handler).PayAsync(Request);

        Assert.Equal(BillerResultStatus.Timeout, result.Status);
        Assert.Contains("503", result.Reason);
    }

    [Fact]
    public async Task CheckStatus_WhenBillerAnswersOk_ReturnsConfirmed()
    {
        var handler = StubHandler.Returning(
            StubHandler.Xml("<StatusResponse><Result>OK</Result><TxnId>AQ-STATUS-1</TxnId></StatusResponse>"));

        var result = await Create(handler).CheckStatusAsync("PAY-2");

        Assert.Equal(BillerResultStatus.Confirmed, result.Status);
        Assert.Equal("AQ-STATUS-1", result.BillerReference);
        Assert.Equal(HttpMethod.Get, handler.Calls[0].Request.Method);
        Assert.Equal("/soap/status/PAY-2", handler.Calls[0].Request.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task CheckStatus_EscapesPaymentReferenceInUrl()
    {
        var handler = StubHandler.Returning(
            StubHandler.Xml("<StatusResponse><Result>OK</Result></StatusResponse>"));

        await Create(handler).CheckStatusAsync("PAY/2");

        Assert.Contains("PAY%2F2", handler.Calls[0].Request.RequestUri!.OriginalString);
    }
}
