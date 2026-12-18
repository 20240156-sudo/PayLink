using Microsoft.EntityFrameworkCore;
using PayLink.API.Billers;
using PayLink.API.Messaging;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Infrastructure;
using PayLink.API.Reconciliation;
using PayLink.API.WalletApi;
using PayLink.Wallet.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Use Render's assigned port, or 8080 locally.
var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// Register OpenAPI and controllers.
builder.Services.AddOpenApi();
builder.Services.AddControllers();

// Part A: Payment Core PostgreSQL persistence.
var connectionString =
    builder.Configuration.GetConnectionString("Default") ?? "";

builder.Services.AddDbContext<PaymentDbContext>(options =>
{
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "ConnectionStrings:Default is required.");
    }

    options.UseNpgsql(
        connectionString,
        npgsql => npgsql.MigrationsHistoryTable(
            "__ef_migrations_payment"));
});

builder.Services.AddScoped<IIdempotencyStore, EfIdempotencyStore>();
builder.Services.AddScoped<IdempotencyService>();
builder.Services.AddScoped<IPaymentRepository, EfPaymentRepository>();

// Part A + C: Callback lookup and outcome sink (registered before AddBillers so TryAddSingleton keeps real implementations).
builder.Services.AddSingleton<IPaymentLookup, RepositoryPaymentLookup>();
builder.Services.AddSingleton<IBillerOutcomeSink, PaymentBillerOutcomeSink>();

// Part C: Billers.
builder.Services.AddBillers(builder.Configuration);

// Part B: Wallet module (accounts, wallet, fees, fraud, catalog) and its endpoints.
builder.Services.AddWalletApi(builder.Configuration);

// Part A + B: Wallet integration.
builder.Services.AddScoped<WalletPaymentCoreBridge>();

builder.Services.AddScoped<
    PayLink.API.PaymentCore.Application.Abstractions.IPaymentFraudChecker>(
    sp => sp.GetRequiredService<WalletPaymentCoreBridge>());

builder.Services.AddScoped<
    PayLink.API.PaymentCore.Application.Abstractions.IPaymentFeeCalculator>(
    sp => sp.GetRequiredService<WalletPaymentCoreBridge>());

builder.Services.AddScoped<
    PayLink.API.PaymentCore.Application.Abstractions.IWalletPaymentGateway>(
    sp => sp.GetRequiredService<WalletPaymentCoreBridge>());

// Part A + C: Biller integration.
builder.Services.AddScoped<
    PayLink.API.PaymentCore.Application.Abstractions.IBillerGateway,
    BillerGateway>();

// Payment Core.
builder.Services.AddScoped<PaymentOrchestrator>();

// Part D: Notifications, messaging and reconciliation.
builder.Services.AddNotifications(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddSingleton<IPaymentRecordSource, EfPaymentRecordSource>();

var app = builder.Build();

// Part D: a fresh deployment needs the wallet and payment tables before serving requests.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();

    var walletDb =
        scope.ServiceProvider.GetRequiredService<WalletDbContext>();

    await walletDb.Database.MigrateAsync();

    var paymentDb =
        scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

    await paymentDb.Database.MigrateAsync();
}

// OpenAPI.
app.MapOpenApi();

// Part C: Biller endpoints.
app.MapBillerEndpoints();

// Part B: auth, wallet and catalog endpoints.
app.MapWalletEndpoints();

// Health check.
app.MapGet("/health", () =>
{
    return Results.Ok(new
    {
        status = "Healthy",
        service = "PayLink.API"
    });
})
.WithName("HealthCheck")
.WithTags("Health");

// RabbitMQ health check.
app.MapGet("/health/rabbitmq", async (
    RabbitMqConnection connection,
    CancellationToken cancellationToken) =>
{
    try
    {
        var rabbitConnection = await connection.GetConnectionAsync(
            cancellationToken);

        if (!rabbitConnection.IsOpen)
            return Results.StatusCode(503);

        return Results.Ok(new
        {
            status = "Healthy",
            service = "RabbitMQ",
            connected = true
        });
    }
    catch
    {
        return Results.Problem(
            title: "RabbitMQ connection failed",
            statusCode: 503);
    }
})
.WithName("RabbitMqHealthCheck")
.WithTags("Health");

app.MapReconciliationEndpoints();
app.MapControllers();

app.Run();

public partial class Program { }
