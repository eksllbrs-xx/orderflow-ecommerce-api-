using Microsoft.EntityFrameworkCore;
using OrderFlow.Api.Data;
using OrderFlow.Api.Infrastructure;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Structured logging; levels and sinks come from the "Serilog" section of configuration.
builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

var mySql = builder.Configuration.GetConnectionString("OrderFlowDb")
    ?? throw new InvalidOperationException("Connection string 'OrderFlowDb' is missing. Set ConnectionStrings__OrderFlowDb (see README).");
var redis = builder.Configuration.GetConnectionString("Redis")
    ?? throw new InvalidOperationException("Connection string 'Redis' is missing. Set ConnectionStrings__Redis (see README).");

builder.Services.AddDbContext<OrderFlowDbContext>(options => options.UseMySQL(mySql));
builder.Services.AddHostedService<DatabaseInitializer>();
builder.Services.AddOrderFlowCaching(redis);

// A single clock for the whole app, so tests can control time.
builder.Services.AddSingleton(TimeProvider.System);

// Every error response uses the RFC 9457 ProblemDetails format.
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddOrderFlowHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // interactive API docs at /scalar
}

app.MapOrderFlowHealthChecks();

app.Run();

// Exposes the implicit Program class to WebApplicationFactory in the integration tests.
public partial class Program;
