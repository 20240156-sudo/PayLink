
using PayLink.API.Messaging;
using PayLink.API.Billers;
using PayLink.API.Notifications;
using PayLink.API.Reconciliation;


var builder = WebApplication.CreateBuilder(args);

// Use Render's assigned port, or 8080 locally.
var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// Register OpenAPI services
builder.Services.AddOpenApi();

// Part C: Register billers, factory and retry runner.
builder.Services.AddBillers(builder.Configuration);

// Part D: Payment observers and notifications.
builder.Services.AddNotifications(builder.Configuration);

// Part D: Register RabbitMQ messaging services.
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddSingleton<IPaymentRecordSource, EmptyPaymentRecordSource>();

var app = builder.Build();

// Configure OpenAPI endpoint
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Part C: Biller endpoints
app.MapBillerEndpoints();

// Part D: Health Check Endpoint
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

// Part D: RabbitMQ connection health check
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
app.Run();

public partial class Program { }
