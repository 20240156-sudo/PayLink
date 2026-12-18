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

// Part A: Payment Core temporary development implementations.
builder.Services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
builder.Services.AddSingleton<IdempotencyService>();
builder.Services.AddSingleton<IPaymentRepository, InMemoryPaymentRepository>();

// PaymentOrchestrator registration will follow after
// concrete B and C service implementations are available.

// Part C: Billers.
builder.Services.AddBillers(builder.Configuration);

// Part B: Wallet module (accounts, wallet, fees, fraud, catalog) and its endpoints.
builder.Services.AddWalletApi(builder.Configuration);

// Part D: Notifications, messaging and reconciliation.
builder.Services.AddNotifications(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddSingleton<IPaymentRecordSource, EmptyPaymentRecordSource>();

var app = builder.Build();

// Part D: a fresh deployment needs the wallet tables before serving requests.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
    await db.Database.MigrateAsync();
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
