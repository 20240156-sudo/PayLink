
using Microsoft.EntityFrameworkCore;
using PayLink.API.Billers;
using PayLink.API.Messaging;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Infrastructure;
using PayLink.API.PaymentCore.Infrastructure.Persistence;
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

// Part A: durable Payment Core persistence.
var paymentConnection = builder.Configuration.GetConnectionString("Default");

if (!string.IsNullOrWhiteSpace(paymentConnection))
{
    builder.Services.AddDbContext<PaymentCoreDbContext>(options =>
        options.UseNpgsql(paymentConnection, npgsql =>
            npgsql.MigrationsHistoryTable("__ef_migrations_payment_core")));

    builder.Services.AddScoped<
        INotificationDeliveryStore,
        EfNotificationDeliveryStore>();

    builder.Services.AddScoped<
        IReconciliationReportStore,
        EfReconciliationReportStore>();

    builder.Services.AddScoped<IPaymentRepository, EfPaymentRepository>();
    builder.Services.AddScoped<IIdempotencyStore, EfIdempotencyStore>();
    builder.Services.AddScoped<IPaymentRecordSource, EfPaymentRecordSource>();
}
else
{
    // Keeps non-database unit-test/CI host startup possible.
    builder.Services.AddSingleton<IPaymentRepository, InMemoryPaymentRepository>();
    builder.Services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
    builder.Services.AddSingleton<IPaymentRecordSource, EmptyPaymentRecordSource>();
    builder.Services.AddSingleton<IReconciliationReportStore, InMemoryReconciliationReportStore>();
}

builder.Services.AddScoped<IdempotencyService>();

// Part A callbacks and lookup: register before AddBillers so TryAddSingleton
// does not fall back to DevPlaceholders.
builder.Services.AddSingleton<IPaymentLookup, PaymentCorePaymentLookup>();
builder.Services.AddSingleton<IBillerOutcomeSink, PaymentCoreBillerOutcomeSink>();

// Part C: Billers.
builder.Services.AddBillers(builder.Configuration);

// Part B: Wallet module.
builder.Services.AddWalletApi(builder.Configuration);

// Bridge Payment Core to Wallet and Biller modules.
builder.Services.AddScoped<IPaymentFraudChecker, PaymentCoreFraudAdapter>();

builder.Services.AddScoped<
    PayLink.API.PaymentCore.Application.Abstractions.IPaymentFeeCalculator,
    PaymentCoreFeeAdapter>();

builder.Services.AddScoped<
    PayLink.API.PaymentCore.Application.Abstractions.IWalletPaymentGateway,
    PaymentCoreWalletAdapter>();

builder.Services.AddScoped<IBillerGateway, PaymentCoreBillerAdapter>();
builder.Services.AddScoped<PaymentOrchestrator>();

// Part D: Notifications, messaging and reconciliation.
builder.Services.AddNotifications(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration);

var app = builder.Build();

// Apply migrations when configured.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
    await db.Database.MigrateAsync();

    if (!string.IsNullOrWhiteSpace(
        app.Configuration.GetConnectionString("Default")))
    {
        var paymentDb =
            scope.ServiceProvider.GetRequiredService<PaymentCoreDbContext>();

        await paymentDb.Database.MigrateAsync();
    }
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
