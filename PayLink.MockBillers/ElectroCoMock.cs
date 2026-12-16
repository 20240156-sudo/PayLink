using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// ElectroCo v2 mock: new field names, piasters, signed requests.
// Secret comes from ELECTROCO_SIGNING_SECRET (must equal Billers:ElectroCo:SigningSecret in the API).
public static class ElectroCoMock
{
    public static void MapElectroCoMock(this IEndpointRouteBuilder app)
    {
        var secret = Environment.GetEnvironmentVariable("ELECTROCO_SIGNING_SECRET") ?? "dev-electroco-secret";
        var paid = new ConcurrentDictionary<string, string>();

        bool ValidSignature(HttpRequest request, string signedData)
        {
            var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(signedData))).ToLowerInvariant();
            return request.Headers["X-Signature"].ToString() == expected;
        }

        app.MapPost("/v2/payments", async (HttpRequest http) =>
        {
            using var reader = new StreamReader(http.Body);
            var body = await reader.ReadToEndAsync();
            if (!ValidSignature(http, body))
                return Results.Json(new { status = "REFUSED", error_code = "EC2-401", message = "Invalid signature" }, statusCode: 401);

            using var doc = JsonDocument.Parse(body);
            var reference = doc.RootElement.GetProperty("payment_ref").GetString()!;

            var mode = MockModes.Get("electroco");
            if (mode == "refuse")
                return Results.Ok(new { status = "REFUSED", error_code = "EC-100", message = "Invalid meter number" });

            var txn = paid.GetOrAdd(reference, _ => "EC-" + Guid.NewGuid().ToString("N")[..8]);
            if (mode == "slow") await Task.Delay(TimeSpan.FromSeconds(12));
            if (mode == "silent") await Task.Delay(Timeout.InfiniteTimeSpan);
            return Results.Ok(new { status = "PAID", transaction_id = txn });
        });

        app.MapGet("/v2/payments/{reference}", (string reference, HttpRequest http) =>
        {
            if (!ValidSignature(http, reference))
                return Results.Json(new { status = "REFUSED", error_code = "EC2-401", message = "Invalid signature" }, statusCode: 401);
            return paid.TryGetValue(reference, out var txn)
                ? Results.Ok(new { status = "PAID", transaction_id = txn })
                : Results.NotFound();
        });
    }
}
