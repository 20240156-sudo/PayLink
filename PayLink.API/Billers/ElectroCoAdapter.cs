
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PayLink.API.Billers;

// ElectroCo API v2: new field names, amounts in piasters, every request signed.
// The exact contract details are the team's mock implementation.
public sealed class ElectroCoAdapter : IBillerAdapter
{
    private readonly HttpClient _http;
    private readonly TimeSpan _timeout;
    private readonly string _signingSecret;

    public ElectroCoAdapter(HttpClient http, TimeSpan timeout, string signingSecret)
    {
        _http = http;
        _timeout = timeout;
        _signingSecret = signingSecret;
    }

    public string BillerCode => "ELECTROCO";

    public Task<BillerResult> PayAsync(
        BillerPaymentRequest request,
        CancellationToken ct = default) =>
        BillerCall.RunAsync(_timeout, ct, async token =>
        {
            var payload = new ElectroCoV2PayRequest(
                request.SubscriberIdentifier,
                ToPiasters(request.Amount),
                request.PaymentReference);

            var json = JsonSerializer.Serialize(payload);

            using var message = new HttpRequestMessage(
                HttpMethod.Post, "v2/payments")
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };

            message.Headers.Add("X-Signature", Sign(json));

            using var response = await _http.SendAsync(message, token);

            return await ReadAsync(response, token);
        });

    public Task<BillerResult> CheckStatusAsync(
        string paymentReference,
        CancellationToken ct = default) =>
        BillerCall.RunAsync(_timeout, ct, async token =>
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Get,
                $"v2/payments/{Uri.EscapeDataString(paymentReference)}");

            // GET request is signed using the payment reference.
            message.Headers.Add("X-Signature", Sign(paymentReference));

            using var response = await _http.SendAsync(message, token);

            return await ReadAsync(response, token);
        });

    // Convert pounds to piasters using decimal arithmetic.
    private static long ToPiasters(decimal pounds) =>
        (long)decimal.Round(
            pounds * 100m,
            0,
            MidpointRounding.AwayFromZero);

    // Generate an HMAC-SHA256 signature.
    private string Sign(string data) =>
        Convert.ToHexString(
            HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(_signingSecret),
                Encoding.UTF8.GetBytes(data)))
            .ToLowerInvariant();

    private static async Task<BillerResult> ReadAsync(
        HttpResponseMessage response,
        CancellationToken token)
    {
        // HTTP 401 means ElectroCo rejected the request signature.
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            var responseJson = await response.Content.ReadAsStringAsync(token);

            ElectroCoV2Response? unauthorizedDto;

            try
            {
                unauthorizedDto =
                    JsonSerializer.Deserialize<ElectroCoV2Response>(responseJson);
            }
            catch (JsonException)
            {
                return new BillerResult(
                    BillerResultStatus.Refused,
                    ErrorCode: "EC2-401",
                    Reason: "Invalid signature");
            }

            return new BillerResult(
                BillerResultStatus.Refused,
                ErrorCode: unauthorizedDto?.ErrorCode ?? "EC2-401",
                Reason: unauthorizedDto?.Message ?? "Invalid signature");
        }

        // Other unsuccessful responses remain uncertain outcomes.
        if (!response.IsSuccessStatusCode)
        {
            return new BillerResult(
                BillerResultStatus.Timeout,
                Reason: $"Biller returned HTTP {(int)response.StatusCode}");
        }

        ElectroCoV2Response? dto;

        try
        {
            var responseJson = await response.Content.ReadAsStringAsync(token);

            dto = JsonSerializer.Deserialize<ElectroCoV2Response>(responseJson);
        }
        catch (JsonException)
        {
            return new BillerResult(
                BillerResultStatus.Timeout,
                Reason: "Biller returned an unreadable response");
        }

        if (dto is null)
        {
            return new BillerResult(
                BillerResultStatus.Timeout,
                Reason: "Empty biller response");
        }

        return dto.Status switch
        {
            "PAID" => new BillerResult(
                BillerResultStatus.Confirmed,
                BillerReference: dto.TransactionId),

            "REFUSED" => new BillerResult(
                BillerResultStatus.Refused,
                ErrorCode: dto.ErrorCode,
                Reason: dto.Message),

            _ => new BillerResult(
                BillerResultStatus.Timeout,
                Reason: "Unrecognised biller response")
        };
    }
}

internal sealed record ElectroCoV2PayRequest(
    [property: JsonPropertyName("meter_no")] string MeterNo,
    [property: JsonPropertyName("amount_piasters")] long AmountPiasters,
    [property: JsonPropertyName("payment_ref")] string PaymentRef);

internal sealed record ElectroCoV2Response(
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("transaction_id")] string? TransactionId,
    [property: JsonPropertyName("error_code")] string? ErrorCode,
    [property: JsonPropertyName("message")] string? Message);
