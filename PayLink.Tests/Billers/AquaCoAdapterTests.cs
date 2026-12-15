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

    // Hard case 3 (Billers side): AquaCo refuses with an error code -> Refused with a clear reason.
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
}
