using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

// Hard case 2: ElectroCo does not answer in time -> Timeout
// (Payment Processing then moves the payment to Unknown and keeps funds held).
public class ElectroCoAdapterTimeoutTests
{
    [Fact]
    public async Task Pay_WhenBillerDoesNotAnswerInTime_ReturnsTimeout()
    {
        var http = new HttpClient(new NeverRespondsHandler()) { BaseAddress = new Uri("http://electroco.test/") };
        // The real value (10 s) comes from configuration; tests use a tiny one.
        var adapter = new ElectroCoAdapter(http, TimeSpan.FromMilliseconds(100));

        var result = await adapter.PayAsync(new BillerPaymentRequest("PAY-1", "METER-123", 350.00m));

        Assert.Equal(BillerResultStatus.Timeout, result.Status);
    }

    [Fact]
    public async Task Pay_WhenCallerCancels_DoesNotReportTimeout()
    {
        var http = new HttpClient(new NeverRespondsHandler()) { BaseAddress = new Uri("http://electroco.test/") };
        var adapter = new ElectroCoAdapter(http, TimeSpan.FromSeconds(30));
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => adapter.PayAsync(new BillerPaymentRequest("PAY-1", "METER-123", 350.00m), cts.Token));
    }
}
