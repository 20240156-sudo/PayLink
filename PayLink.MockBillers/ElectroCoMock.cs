using System.Collections.Concurrent;

// ElectroCo v1 mock. Fast, JSON. PLACEHOLDER CONTRACT (team's own, not the instructors').
public static class ElectroCoMock
{
    public static void MapElectroCoMock(this IEndpointRouteBuilder app)
    {
        var paid = new ConcurrentDictionary<string, string>();   // reference -> transaction id

        app.MapPost("/v1/payments", async (ElectroCoRequest req) =>
        {
            var mode = MockModes.Get("electroco");
            if (mode == "refuse")
                return Results.Ok(new { status = "REFUSED", errorCode = "EC-100", message = "Invalid meter number" });

            // Biller records the payment first, then may answer late (hard case 2).
            var txn = paid.GetOrAdd(req.Reference, _ => "EC-" + Guid.NewGuid().ToString("N")[..8]);
            if (mode == "slow") await Task.Delay(TimeSpan.FromSeconds(12));
            if (mode == "silent") await Task.Delay(Timeout.InfiniteTimeSpan);
            return Results.Ok(new { status = "PAID", transactionId = txn });
        });

        app.MapGet("/v1/payments/{reference}", (string reference) =>
            paid.TryGetValue(reference, out var txn)
                ? Results.Ok(new { status = "PAID", transactionId = txn })
                : Results.NotFound());
    }
}

public record ElectroCoRequest(string MeterNumber, decimal Amount, string Reference);
