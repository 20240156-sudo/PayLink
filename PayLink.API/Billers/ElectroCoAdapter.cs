using System.Net.Http.Json;

namespace PayLink.API.Billers;

// COMMIT 3 (GREEN): smallest code that makes the timeout test pass.
// PLACEHOLDER: the request body below is NOT the instructors' contract.
// Replace it once the real ElectroCo v1 contract is confirmed (assumption A-09).
public sealed class ElectroCoAdapter : IBillerAdapter
{
    private readonly HttpClient _http;  //sends HTTP requests to ElectroCo.
    private readonly TimeSpan _timeout;  //defines how long we're willing to wait.

    public ElectroCoAdapter(HttpClient http, TimeSpan timeout)
    {
        _http = http;
        _timeout = timeout;
    }

    public async Task<BillerResult> PayAsync(BillerPaymentRequest request, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_timeout);
        try
        {
            using var response = await _http.PostAsJsonAsync("payments", request, cts.Token);
            // Other outcomes (confirmed / refused) are the next TDD slices.
            throw new NotImplementedException("Next TDD slice: map ElectroCo responses.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new BillerResult(BillerResultStatus.Timeout, Reason: "Biller did not answer in time");
        }
    }
}
