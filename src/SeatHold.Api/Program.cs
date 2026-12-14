using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SeatHold.Api.HealthChecks;
using SeatHold.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console());

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new() { Title = "SeatHold API", Version = "v1" });
});

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddCheck<SqlServerHealthCheck>("database")
    .AddCheck<RedisHealthCheck>("redis");

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthorization();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = WriteHealthResponseAsync
});

app.MapControllers();

app.Run();

static Task WriteHealthResponseAsync(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json";

    static string FormatStatus(HealthReport report, string key)
    {
        if (!report.Entries.TryGetValue(key, out var entry))
        {
            return HealthStatus.Unhealthy.ToString();
        }

        if (entry.Data.ContainsKey(RedisHealthCheck.NotConfiguredKey))
        {
            return "NotConfigured";
        }

        return entry.Status.ToString();
    }

    var payload = new
    {
        status = report.Status.ToString(),
        database = FormatStatus(report, "database"),
        redis = FormatStatus(report, "redis")
    };

    return context.Response.WriteAsync(JsonSerializer.Serialize(payload));
}

public partial class Program;
