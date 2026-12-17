var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient();
var app = builder.Build();

app.MapGet("/health", () => Results.Ok("ok"));
app.MapGet("/control", () => Results.Ok(MockModes.Snapshot()));
app.MapPost("/control/{biller}/{mode}", (string biller, string mode) =>
{
    MockModes.Set(biller, mode);
    return Results.Ok(new { biller, mode = MockModes.Get(biller) });
});

app.MapElectroCoMock();
app.MapAquaCoMock();
app.MapTopUpNetMock();

app.Run();
