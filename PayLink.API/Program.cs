using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PayLink.API.Billers;
using PayLink.API.Messaging;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Infrastructure;
using PayLink.API.PaymentCore.Infrastructure.Integration;
using PayLink.API.Reconciliation;
using PayLink.API.WalletApi;
using PayLink.Wallet.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Use Render's assigned port, or 8080 locally.
var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// Register OpenAPI and controllers.
builder.Services.AddOpenApi();
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Part B: real PostgreSQL-backed Wallet, Fraud, Fees and Catalog implementations.
builder.Services.AddWalletApi(builder.Configuration);

// Part C: real biller adapters and callback infrastructure.
builder.Services.AddBillers(builder.Configuration);

// Part A: persistent payment/idempotency storage in the same PostgreSQL database.
builder.Services.AddScoped<PaymentCorePostgresStore>();
builder.Services.AddScoped<IPaymentRepository>(sp => sp.GetRequiredService<PaymentCorePostgresStore>());
builder.Services.AddScoped<IIdempotencyStore>(sp => sp.GetRequiredService<PaymentCorePostgresStore>());
builder.Services.AddScoped<IdempotencyService>();
builder.Services.AddScoped<PaymentBillerContextResolver>();
builder.Services.AddScoped<IPaymentFraudChecker, FraudPaymentCheckerAdapter>();
builder.Services.AddScoped<IPaymentFeeCalculator, FeePaymentCalculatorAdapter>();
builder.Services.AddScoped<PayLink.API.PaymentCore.Application.Abstractions.IWalletPaymentGateway, WalletPaymentGatewayAdapter>();
builder.Services.AddScoped<PayLink.API.PaymentCore.Application.Abstractions.IBillerGateway, BillerGatewayAdapter>();
builder.Services.AddSingleton<UnknownPaymentReconciliationQueue>();
builder.Services.AddHostedService<UnknownPaymentReconciliationWorker>();
builder.Services.AddScoped<PaymentOrchestrator>();

// Replace Part C's development placeholders with the real Part-A payment lookup/outcome handler.
builder.Services.Replace(ServiceDescriptor.Scoped<IPaymentLookup, PaymentLookup>());
builder.Services.Replace(ServiceDescriptor.Scoped<IBillerOutcomeSink, PaymentBillerOutcomeSink>());

// Part D: Notifications, messaging and reconciliation.
builder.Services.AddNotifications(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddScoped<IPaymentRecordSource, PaymentRecordSource>();

var app = builder.Build();

// OpenAPI.
app.MapOpenApi();

// Apply Part B's EF migrations and Part A's schema when a database is configured.
// Keep the health endpoint usable in lightweight environments without PostgreSQL.
if (!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Default")))
{
    using var scope = app.Services.CreateScope();
    var walletDb = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
    await walletDb.Database.MigrateAsync();
    await PaymentCoreSchema.EnsureCreatedAsync(walletDb);
}

// Part B and C endpoints.
app.MapWalletEndpoints();
app.MapBillerEndpoints();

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
