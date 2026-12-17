namespace PayLink.API.Billers;

// Shared timeout handling. If the biller gives no usable answer, the result is
// Timeout (payment becomes Unknown, money stays held). Never guess "refused".
internal static class BillerCall
{
    public static async Task<BillerResult> RunAsync(
        TimeSpan timeout,
        CancellationToken ct,
        Func<CancellationToken, Task<BillerResult>> action)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            return await action(cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new BillerResult(BillerResultStatus.Timeout, Reason: "Biller did not answer in time");
        }
        catch (HttpRequestException)
        {
            return new BillerResult(BillerResultStatus.Timeout, Reason: "Biller could not be reached");
        }
    }
}
