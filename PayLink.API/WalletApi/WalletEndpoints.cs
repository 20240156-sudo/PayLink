using PayLink.Wallet.Application;
using PayLink.Wallet.Contracts;
using PayLink.Wallet.Infrastructure;

namespace PayLink.API.WalletApi;

public record RegisterRequest(string Name, string PhoneNumber, string Password);
public record LoginRequest(string PhoneNumber, string Password);
public record TopUpRequest(decimal Amount, string OperationId);

public static class WalletEndpoints
{
    // Part B: accounts, wallet and catalog endpoints
    public static IEndpointRouteBuilder MapWalletEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Accounts");

        auth.MapPost("/register", Register)
            .WithName("RegisterCustomer")
            .WithSummary("Register a new customer and create the wallet")
            .Produces(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict);

        auth.MapPost("/login", Login)
            .WithName("Login")
            .WithSummary("Log in with phone number and password")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        var wallet = app.MapGroup("/api/wallet/{customerId:guid}").WithTags("Wallet");

        wallet.MapPost("/top-up", TopUp)
            .WithName("TopUpWallet")
            .WithSummary("Add money to the wallet (repeating the same operationId changes nothing)")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        wallet.MapGet("/balance", GetBalance)
            .WithName("GetWalletBalance")
            .WithSummary("Current available balance")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        wallet.MapGet("/history", GetHistory)
            .WithName("GetWalletHistory")
            .WithSummary("Ledger history, newest first")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        var catalog = app.MapGroup("/api/catalog").WithTags("Biller catalog");

        catalog.MapGet("/billers/{billerId:guid}", GetBiller)
            .WithName("GetBiller")
            .WithSummary("One biller")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        catalog.MapGet("/billers/{billerId:guid}/services", GetBillerServices)
            .WithName("GetBillerServices")
            .WithSummary("All services of a biller")
            .Produces(StatusCodes.Status200OK);

        catalog.MapGet("/services/{serviceId:guid}", GetService)
            .WithName("GetService")
            .WithSummary("One service with its min/max amount and required fields")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        catalog.MapGet("/services/{serviceId:guid}/fee", GetFee)
            .WithName("GetServiceFee")
            .WithSummary("Fee for a bill amount (shows which fee rule was applied)")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        app.MapCatalogAdminEndpoints();
        app.MapCustomerAdminEndpoints();

        return app;
    }

    private static IResult Register(RegisterRequest request, RegistrationService registration, IAuditLog audit)
    {
        var result = registration.Register(request.Name ?? "", request.PhoneNumber ?? "", request.Password ?? "");

        if (!result.Success)
        {
            var status = result.Error == "VALIDATION_ERROR" ? StatusCodes.Status400BadRequest : StatusCodes.Status409Conflict;
            return Results.Json(new { error = result.Error }, statusCode: status);
        }

        var customerId = result.Customer!.Id;
        audit.Record(customerId, "CUSTOMER_REGISTERED", "customer", customerId.ToString());

        return Results.Created(
            $"/api/wallet/{customerId}/balance",
            new { customerId, walletId = result.Wallet!.Id });
    }

    private static IResult Login(LoginRequest request, AuthService auth, IAuditLog audit)
    {
        var phone = request.PhoneNumber ?? "";
        var result = auth.Login(phone, request.Password ?? "", DateTime.UtcNow);

        if (result.Success)
        {
            var userId = result.UserId!.Value;
            audit.Record(userId, "LOGIN_SUCCESS", "account", userId.ToString());
            return Results.Ok(new { userId, role = result.Role });
        }

        audit.Record(null, "LOGIN_FAILED", "account", MaskPhone(phone), result.Error);

        var status = result.Error == "ACCOUNT_BLOCKED" ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized;
        return Results.Json(new { error = result.Error }, statusCode: status);
    }

    private static IResult TopUp(Guid customerId, TopUpRequest request, WalletService wallets, IAuditLog audit)
    {
        if (string.IsNullOrWhiteSpace(request.OperationId))
            return Results.Json(new { error = "MISSING_OPERATION_ID" }, statusCode: StatusCodes.Status400BadRequest);

        var result = wallets.TopUp(customerId, request.Amount, request.OperationId);

        if (!result.Success)
        {
            var error = result.Error ?? "TOP_UP_FAILED";
            var status = error.Contains("NOT_FOUND") ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest;
            return Results.Json(new { error }, statusCode: status);
        }

        audit.Record(customerId, "WALLET_TOP_UP", "wallet", customerId.ToString(),
            $"amount={request.Amount}; operationId={request.OperationId}");

        return Results.Ok(new { balance = result.Balance, currency = "EGP" });
    }

    private static IResult GetBalance(Guid customerId, WalletService wallets)
    {
        var balance = wallets.GetBalance(customerId);

        return balance is null
            ? Results.Json(new { error = "WALLET_NOT_FOUND" }, statusCode: StatusCodes.Status404NotFound)
            : Results.Ok(new { customerId, balance = balance.Value, currency = "EGP" });
    }

    private static IResult GetHistory(Guid customerId, WalletService wallets)
    {
        var history = wallets.GetHistory(customerId);

        return history is null
            ? Results.Json(new { error = "WALLET_NOT_FOUND" }, statusCode: StatusCodes.Status404NotFound)
            : Results.Ok(history);
    }

    private static async Task<IResult> GetBiller(Guid billerId, IBillerCatalog catalog)
    {
        var biller = await catalog.GetBillerAsync(billerId);

        return biller is null
            ? Results.Json(new { error = "BILLER_NOT_FOUND" }, statusCode: StatusCodes.Status404NotFound)
            : Results.Ok(biller);
    }

    private static async Task<IResult> GetBillerServices(Guid billerId, IBillerCatalog catalog) =>
        Results.Ok(await catalog.GetServicesForBillerAsync(billerId));

    private static async Task<IResult> GetService(Guid serviceId, IBillerCatalog catalog)
    {
        var service = await catalog.GetServiceAsync(serviceId);

        return service is null
            ? Results.Json(new { error = "SERVICE_NOT_FOUND" }, statusCode: StatusCodes.Status404NotFound)
            : Results.Ok(service);
    }

    private static async Task<IResult> GetFee(Guid serviceId, decimal amount, IBillerCatalog catalog, IPaymentFeeCalculator fees)
    {
        var service = await catalog.GetServiceAsync(serviceId);
        if (service is null)
            return Results.Json(new { error = "SERVICE_NOT_FOUND" }, statusCode: StatusCodes.Status404NotFound);

        if (amount <= 0)
            return Results.Json(new { error = "INVALID_AMOUNT" }, statusCode: StatusCodes.Status400BadRequest);

        var fee = await fees.CalculateAsync(new FeeRequest(service.BillerId, serviceId, amount, DateTime.UtcNow));

        return Results.Ok(new
        {
            serviceId,
            billAmount = amount,
            fee = fee.Fee,
            total = amount + fee.Fee,
            rule = fee.RuleApplied
        });
    }

    // the audit log never stores a full phone number
    private static string MaskPhone(string phone) =>
        phone.Length > 4 ? "***" + phone[^4..] : "***";
}