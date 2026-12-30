using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using RateAlerts.Api;
using RateAlerts.Api.Alerts;
using RateAlerts.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AlertsDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("RateAlerts")));
builder.Services.AddSingleton(TimeProvider.System);

// The web defaults accept quoted numbers such as "6.5".
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

// Outside Development, unreadable bodies otherwise return a 400 with no content instead of throwing.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapAlertEndpoints();

app.Run();

public partial class Program;
