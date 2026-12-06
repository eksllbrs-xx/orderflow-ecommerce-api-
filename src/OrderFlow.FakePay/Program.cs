using Scalar.AspNetCore;
using Serilog;

// FakePay: a payment-gateway simulator, so OrderFlow can be built and tested without
// a real payment provider account (ADR-001). No real money or card data is involved.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapHealthChecks("/health").WithTags("Health");

app.Run();

namespace OrderFlow.FakePay
{
    /// <summary>
    /// Marker for WebApplicationFactory in the integration tests. Both FakePay and the API have a public
    /// top-level Program class, so the test project references FakePay under an alias and uses this type.
    /// </summary>
    public sealed class FakePayEntryPoint;
}
