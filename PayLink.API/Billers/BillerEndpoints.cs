namespace PayLink.API.Billers;

// Part C's REST endpoints (documented in OpenAPI through the With... calls).
public static class BillerEndpoints
{
    public static IEndpointRouteBuilder MapBillerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/billers").WithTags("Billers");

        group.MapPost("/topupnet/callback", async (TopUpNetCallback callback, TopUpNetCallbackHandler handler, CancellationToken ct) =>
            {
                var outcome = await handler.HandleAsync(callback, ct);
                IResult result = outcome switch
                {
                    CallbackOutcome.Processed => Results.Ok(new { outcome = "processed" }),
                    CallbackOutcome.IgnoredDuplicate => Results.Ok(new { outcome = "duplicate_ignored" }),
                    CallbackOutcome.Conflict => Results.Conflict(new { outcome = "conflict_flagged_for_support" }),
                    CallbackOutcome.UnknownReference => Results.NotFound(new { outcome = "unknown_reference" }),
                    _ => Results.BadRequest(new { outcome = "invalid_callback" })
                };
                return result;
            })
            .WithName("TopUpNetCallback")
            .WithSummary("Receive TopUpNet's final result for a top-up")
            .WithDescription("Status must be 'success' or 'failed'. A repeated identical callback is ignored and logged (200). A different status after a final one returns 409 and is flagged for support. Unknown reference returns 404.")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        group.MapGet("/{billerCode}/payments/{reference}/status", async (string billerCode, string reference, BillerAdapterFactory factory, CancellationToken ct) =>
            {
                IBillerAdapter adapter;
                try
                {
                    adapter = factory.For(billerCode);
                }
                catch (UnknownBillerException)
                {
                    return Results.NotFound(new { error = "unknown_biller" });
                }

                var result = await adapter.CheckStatusAsync(reference, ct);
                return Results.Ok(new
                {
                    status = result.Status.ToString(),
                    billerReference = result.BillerReference,
                    errorCode = result.ErrorCode,
                    reason = result.Reason
                });
            })
            .WithName("GetBillerPaymentStatus")
            .WithSummary("Ask a biller for the current status of a payment")
            .WithDescription("Support/admin use. 'Timeout' here means the biller gave no usable answer, so the payment is still unknown.")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
