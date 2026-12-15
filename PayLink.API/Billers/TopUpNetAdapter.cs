using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace PayLink.API.Billers;

// TopUpNet: asynchronous. It answers "accepted" first and calls our callback later.
// PLACEHOLDER CONTRACT (team mock, assumption A-09).
public sealed class TopUpNetAdapter : IBillerAdapter
{
    private readonly HttpClient _http;
    private readonly TimeSpan _timeout;
    private readonly string _callbackUrl;

    public TopUpNetAdapter(HttpClient http, TimeSpan timeout, string callbackUrl)
    {
        _http = http;
        _timeout = timeout;
        _callbackUrl = callbackUrl;
    }

    public string BillerCode => "TOPUPNET";

    public Task<BillerResult> PayAsync(BillerPaymentRequest request, CancellationToken ct = default) =>
        BillerCall.RunAsync(_timeout, ct, async token =>
        {
            var body = new TopUpNetRequest(request.SubscriberIdentifier, request.Amount, request.PaymentReference, _callbackUrl);
            using var response = await _http.PostAsJsonAsync("topup", body, token);
            return await ReadAsync(response, token);
        });

    public Task<BillerResult> CheckStatusAsync(string paymentReference, CancellationToken ct = default) =>
        BillerCall.RunAsync(_timeout, ct, async token =>
        {
            using var response = await _http.GetAsync($"topup/{Uri.EscapeDataString(paymentReference)}", token);
            return await ReadAsync(response, token);
        });

    private static async Task<BillerResult> ReadAsync(HttpResponseMessage response, CancellationToken token)
    {
        if (!response.IsSuccessStatusCode)
            return new BillerResult(BillerResultStatus.Timeout, Reason: $"Biller returned HTTP {(int)response.StatusCode}");

        var dto = await response.Content.ReadFromJsonAsync<TopUpNetResponse>(token);
        if (dto is null)
            return new BillerResult(BillerResultStatus.Timeout, Reason: "Empty biller response");

        return dto.Status switch
        {
            "accepted" => new BillerResult(BillerResultStatus.Accepted, BillerReference: dto.TransactionId),
            "success" => new BillerResult(BillerResultStatus.Confirmed, BillerReference: dto.TransactionId),
            "failed" => new BillerResult(BillerResultStatus.Refused, Reason: dto.Message ?? "TopUpNet refused the top-up."),
            _ => new BillerResult(BillerResultStatus.Timeout, Reason: "Unrecognised biller response")
        };
    }
}

internal sealed record TopUpNetRequest(
    [property: JsonPropertyName("phone")] string Phone,
    [property: JsonPropertyName("amount")] decimal Amount,
    [property: JsonPropertyName("reference")] string Reference,
    [property: JsonPropertyName("callbackUrl")] string CallbackUrl);

internal sealed record TopUpNetResponse(
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("transactionId")] string? TransactionId,
    [property: JsonPropertyName("message")] string? Message);

// Body that TopUpNet sends to our callback endpoint.
public sealed record TopUpNetCallback(
    [property: JsonPropertyName("reference")] string? Reference,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("transactionId")] string? TransactionId);
