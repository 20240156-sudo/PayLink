namespace PayLink.API.Reconciliation;

// Development placeholder until Part A registers the real source.
public sealed class EmptyPaymentRecordSource : IPaymentRecordSource
{
    public Task<IReadOnlyList<PaymentRecord>> GetAsync(string billerCode, DateOnly day, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<PaymentRecord>>([]);
}

public static class ReconciliationEndpoints
{
    public static void MapReconciliationEndpoints(this IEndpointRouteBuilder app)
    {
        // Body is the settlement CSV as text. No authentication yet.
        app.MapPost("/api/admin/reconciliation/{billerCode}", async (
            string billerCode, DateOnly day, HttpRequest request,
            IPaymentRecordSource source, CancellationToken ct) =>
        {
            using var reader = new StreamReader(request.Body);
            var csv = await reader.ReadToEndAsync(ct);

            try
            {
                var settled = SettlementFile.Parse(csv);
                var records = await source.GetAsync(billerCode, day, ct);
                return Results.Ok(new { billerCode, day, differences = Reconciler.Compare(records, settled) });
            }
            catch (FormatException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("Reconcile")
        .WithTags("Admin");
    }
}
