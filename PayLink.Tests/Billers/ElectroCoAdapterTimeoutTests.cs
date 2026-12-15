using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

// COMMIT 2 (RED): this test must fail first (ElectroCoAdapter does not exist yet).
// Hard case 2: ElectroCo does not answer in time -> result is Timeout
// (Payment Processing then moves the payment to Unknown and keeps funds held).
public class ElectroCoAdapterTimeoutTests
{
    private sealed class NeverRespondsHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage();
        }
    }

    [Fact]
    public async Task Pay_WhenBillerDoesNotAnswerInTime_ReturnsTimeout()
    {
        var http = new HttpClient(new NeverRespondsHandler())
        {
            BaseAddress = new Uri("http://electroco.test/")
        };
        // The real value (10 s) comes from configuration; tests use a tiny one.
        var adapter = new ElectroCoAdapter(http, TimeSpan.FromMilliseconds(100));
        var request = new BillerPaymentRequest("PAY-1", "METER-123", 350.00m);

        var result = await adapter.PayAsync(request);

        Assert.Equal(BillerResultStatus.Timeout, result.Status);
    }
}
