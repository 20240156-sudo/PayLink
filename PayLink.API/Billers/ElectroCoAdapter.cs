using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace PayLink.API.Billers;

// ElectroCo v1. PLACEHOLDER CONTRACT: field names below are the team's own mock
// contract, NOT the instructors' (assumption A-09). Replace when confirmed.
public sealed class ElectroCoAdapter : IBillerAdapter
{
    private readonly HttpClient _http;
    private readonly TimeSpan _timeout;

    public ElectroCoAdapter(HttpClient http, TimeSpan timeout)
    {
        _http = http;
        _timeout = timeout;
    }

    public string BillerCode => "ELECTROCO";

    public Task<BillerResult> PayAsync(BillerPaymentRequest request, CancellationToken ct = default) =>
        BillerCall.RunAsync(_timeout, ct, async token =>
        {
            var body = new ElectroCoPayRequest(request.SubscriberIdentifier, request.Amount, request.PaymentReference);
            using var response = await _http.PostAsJsonAsync("v1/payments", body, token);
            return await ReadAsync(response, token);
        });

    public Task<BillerResult> CheckStatusAsync(string paymentReference, CancellationToken ct = default) =>
        BillerCall.RunAsync(_timeout, ct, async token =>
        {
            using var response = await _http.GetAsync($"v1/payments/{Uri.EscapeDataString(paymentReference)}", token);
            return await ReadAsync(response, token);
        });

    private static async Task<BillerResult> ReadAsync(HttpResponseMessage response, CancellationToken token)
    {
        // Any HTTP error (500, 404 on status check...) means we do not KNOW the outcome -> Timeout (Unknown).
        if (!response.IsSuccessStatusCode)
            return new BillerResult(BillerResultStatus.Timeout, Reason: $"Biller returned HTTP {(int)response.StatusCode}");

        var dto = await response.Content.ReadFromJsonAsync<ElectroCoResponse>(token);
        if (dto is null)
            return new BillerResult(BillerResultStatus.Timeout, Reason: "Empty biller response");

        return dto.Status switch
        {
            "PAID" => new BillerResult(BillerResultStatus.Confirmed, BillerReference: dto.TransactionId),
            "REFUSED" => new BillerResult(BillerResultStatus.Refused, ErrorCode: dto.ErrorCode, Reason: dto.Message),
            _ => new BillerResult(BillerResultStatus.Timeout, Reason: "Unrecognised biller response")
        };
    }
}

internal sealed record ElectroCoPayRequest(
    [property: JsonPropertyName("meterNumber")] string MeterNumber,
    [property: JsonPropertyName("amount")] decimal Amount,
    [property: JsonPropertyName("reference")] string Reference);

internal sealed record ElectroCoResponse(
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("transactionId")] string? TransactionId,
    [property: JsonPropertyName("errorCode")] string? ErrorCode,
    [property: JsonPropertyName("message")] string? Message);
