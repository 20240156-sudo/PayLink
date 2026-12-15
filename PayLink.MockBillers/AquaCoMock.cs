using System.Collections.Concurrent;
using System.Xml.Linq;

// AquaCo mock: XML, slow (2 to 4 s), error codes. PLACEHOLDER CONTRACT (team's own).
public static class AquaCoMock
{
    public static void MapAquaCoMock(this IEndpointRouteBuilder app)
    {
        var paid = new ConcurrentDictionary<string, string>();
        static IResult Xml(string xml) => Results.Content(xml, "application/xml");

        app.MapPost("/soap/pay", async (HttpRequest http) =>
        {
            using var reader = new StreamReader(http.Body);
            var root = XDocument.Parse(await reader.ReadToEndAsync()).Root!;
            var reference = root.Element("Ref")?.Value ?? "";

            var mode = MockModes.Get("aquaco");
            if (mode == "silent") await Task.Delay(Timeout.InfiniteTimeSpan);
            await Task.Delay(Random.Shared.Next(2000, 4001));

            if (mode == "refuse")
                return Xml("<PayResponse><Result>ERR</Result><Code>AQ-101</Code></PayResponse>");

            var txn = paid.GetOrAdd(reference, _ => "AQ-" + Guid.NewGuid().ToString("N")[..8]);
            return Xml($"<PayResponse><Result>OK</Result><TxnId>{txn}</TxnId></PayResponse>");
        });

        app.MapGet("/soap/status/{reference}", (string reference) =>
            paid.TryGetValue(reference, out var txn)
                ? Xml($"<PayResponse><Result>OK</Result><TxnId>{txn}</TxnId></PayResponse>")
                : Results.NotFound());
    }
}
