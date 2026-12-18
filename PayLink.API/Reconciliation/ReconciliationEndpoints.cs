using Microsoft.AspNetCore.Mvc;
using PayLink.API.Messaging;

namespace PayLink.API.Reconciliation;

// Fallback used only when database persistence is not configured (for isolated tests/development).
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
            IPaymentRecordSource source, IReconciliationReportStore store,
            CancellationToken ct) =>
        {
            using var reader = new StreamReader(request.Body);
            var csv = await reader.ReadToEndAsync(ct);

            try
            {
                var settled = SettlementFile.Parse(csv);
                var records = await source.GetAsync(billerCode, day, ct);
                var report = new ReconciliationReport(
                    Guid.NewGuid(),
                    billerCode.Trim().ToUpperInvariant(),
                    day,
                    Reconciler.Compare(records, settled));
                await store.SaveAsync(report, ct);
                return Results.Ok(report);
            }
            catch (FormatException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("Reconcile")
        .WithTags("Admin");

        // Event-driven version: accept the file now, compare it in the consumer.
        app.MapPost("/api/admin/reconciliation/{billerCode}/async", async (
            string billerCode, DateOnly day, HttpRequest request,
            RabbitMqBus bus, IConfiguration config, CancellationToken ct) =>
        {
            if (!config.GetValue<bool>("Messaging:Enabled"))
                return Results.Problem(title: "Messaging is disabled", statusCode: 503);

            using var reader = new StreamReader(request.Body);
            var message = new SettlementReceived(
                Guid.NewGuid(), billerCode, day, await reader.ReadToEndAsync(ct));
            await bus.PublishAsync(Queues.SettlementReceived, message, ct);
            return Results.Accepted($"/api/admin/reconciliation/reports/{message.Id}", new { message.Id });
        })
        .WithName("ReconcileAsync")
        .WithTags("Admin");

        app.MapGet("/api/admin/reconciliation/reports/{id:guid}", async (
    Guid id,
    [FromServices] IReconciliationReportStore store,
    CancellationToken ct) =>
{
    var report = await store.FindAsync(id, ct);

    return report is not null
        ? Results.Ok(report)
        : Results.NotFound();
})
.WithName("ReconciliationReport")
.WithTags("Admin");
    }
}
