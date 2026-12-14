
var builder = WebApplication.CreateBuilder(args);

// Register OpenAPI services
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure OpenAPI endpoint
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Configure HTTPS redirection
app.UseHttpsRedirection();

// Health Check Endpoint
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