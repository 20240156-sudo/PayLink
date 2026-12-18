using PayLink.Wallet.Application;
using PayLink.Wallet.Infrastructure;

namespace PayLink.API.WalletApi;

public static class CustomerAdminEndpoints
{
    // FR-2: upgrade a customer to Verified (admin only, X-Admin-Key header)
    public static IEndpointRouteBuilder MapCustomerAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin/customers").WithTags("Customer admin");

        admin.MapPost("/{customerId:guid}/upgrade", UpgradeToVerified)
            .WithName("AdminUpgradeCustomerToVerified")
            .WithSummary("Upgrade a Basic customer to Verified (30,000 EGP daily limit). Already Verified: nothing changes, still 200.")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static IResult UpgradeToVerified(
        Guid customerId, HttpRequest http, IConfiguration config,
        CustomerUpgradeService upgrades, IAuditLog audit)
    {
        var denied = AdminKeyAuthorization.Check(http, config);
        if (denied is not null) return denied;

        var result = upgrades.UpgradeToVerified(customerId);

        switch (result.Status)
        {
            case UpgradeStatus.CustomerNotFound:
                return Results.Json(new { error = "CUSTOMER_NOT_FOUND" }, statusCode: StatusCodes.Status404NotFound);

            case UpgradeStatus.Upgraded:
                // the admin key identifies no person, so the actor is empty (same as the catalog admin calls)
                audit.Record(null, "CUSTOMER_UPGRADED_TO_VERIFIED", "customer", customerId.ToString(),
                    "level=Basic->Verified");
                return Results.Ok(new { customerId, level = "Verified", changed = true });

            default: // AlreadyVerified: nothing changes and no error
                return Results.Ok(new { customerId, level = "Verified", changed = false });
        }
    }
}
