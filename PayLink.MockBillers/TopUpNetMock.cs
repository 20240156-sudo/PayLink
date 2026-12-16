using System.Collections.Concurrent;

// TopUpNet mock: answers "accepted", then calls the callback URL later.
// Delay is TOPUPNET_CALLBACK_DELAY_SECONDS (default 5; real TopUpNet takes minutes).
public static class TopUpNetMock
{
    public static void MapTopUpNetMock(this IEndpointRouteBuilder app)
    {
        var statuses = new ConcurrentDictionary<string, string>();   // reference -> accepted|success|failed
        var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("TOPUPNET_CALLBACK_DELAY_SECONDS"), out var d) ? d : 5;

        app.MapPost("/topup", (TopUpRequest req, IHttpClientFactory clients) =>
        {
            var txn = "TN-" + Guid.NewGuid().ToString("N")[..8];
            statuses[req.Reference] = "accepted";

            _ = Task.Run(async () =>
            {
                try
                {
                    var mode = MockModes.Get("topupnet");
                    if (mode == "silent") return;
                    await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
                    var final = mode == "refuse" ? "failed" : "success";
                    statuses[req.Reference] = final;

                    var http = clients.CreateClient();
                    var body = new { reference = req.Reference, status = final, transactionId = txn };
                    await http.PostAsJsonAsync(req.CallbackUrl, body);
                    if (mode == "duplicate")
                        await http.PostAsJsonAsync(req.CallbackUrl, body);   // hard case 6
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"TopUpNet mock callback failed: {ex.Message}");
                }
            });

            return Results.Accepted(value: new { status = "accepted", transactionId = txn });
        });

        app.MapGet("/topup/{reference}", (string reference) =>
            statuses.TryGetValue(reference, out var status)
                ? Results.Ok(new { status })
                : Results.NotFound());
    }
}

public record TopUpRequest(string Phone, decimal Amount, string Reference, string CallbackUrl);
