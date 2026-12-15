
using PayLink.API.Billers;

var builder = WebApplication.CreateBuilder(args);

// Register OpenAPI services
builder.Services.AddOpenApi();

// Part C: Register billers, factory and retry runner.
builder.Services.AddBillers(builder.Configuration);

var app = builder.Build();

// Configure OpenAPI endpoint
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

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

app.Run();

public partial class Program { }
