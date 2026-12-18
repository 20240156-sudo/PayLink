using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace PayLink.API.Billers;

public sealed class GasCoAdapter : IBillerAdapter
{
    private readonly HttpClient _http;
    private readonly TimeSpan _timeout;

    public GasCoAdapter(HttpClient http, TimeSpan timeout)
    {
        _http = http;
        _timeout = timeout;
    }

    public string BillerCode => "GASCO";

    public Task<BillerResult> PayAsync(BillerPaymentRequest request, CancellationToken ct = default) =>
        BillerCall.RunAsync(_timeout, ct, async token =>
        {
            using var response = await _http.PostAsJsonAsync("gasco/pay", new
            {
                reference = request.PaymentReference,
                meterNumber = request.SubscriberIdentifier,
                amount = request.Amount.ToString("0.00", CultureInfo.InvariantCulture)
            }, token);

            return await ReadAsync(response, token);
        });

    public Task<BillerResult> CheckStatusAsync(string paymentReference, CancellationToken ct = default) =>
        BillerCall.RunAsync(_timeout, ct, async token =>
        {
            using var response = await _http.GetAsync(
                $"gasco/status/{Uri.EscapeDataString(paymentReference)}",
                token);

            return await ReadAsync(response, token);
        });

    private static async Task<BillerResult> ReadAsync(HttpResponseMessage response, CancellationToken token)
    {
        if (!response.IsSuccessStatusCode)
            return new BillerResult(BillerResultStatus.Timeout, Reason: $"Biller returned HTTP {(int)response.StatusCode}");

        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(token));
            var root = doc.RootElement;
            var status = root.TryGetProperty("status", out var s) ? s.GetString() : null;
            var txnId = root.TryGetProperty("transactionId", out var t) ? t.GetString() : null;
            var code = root.TryGetProperty("errorCode", out var c) ? c.GetString() : null;
            var reason = root.TryGetProperty("reason", out var r) ? r.GetString() : null;

            return status?.ToUpperInvariant() switch
            {
                "PAID" => new BillerResult(BillerResultStatus.Confirmed, BillerReference: txnId),
                "REFUSED" => new BillerResult(BillerResultStatus.Refused, ErrorCode: code, Reason: reason ?? "GasCo refused the payment."),
                _ => new BillerResult(BillerResultStatus.Timeout, Reason: "Unrecognised biller response")
            };
        }
        catch (JsonException)
        {
            return new BillerResult(BillerResultStatus.Timeout, Reason: "Unreadable biller response");
        }
    }
}
