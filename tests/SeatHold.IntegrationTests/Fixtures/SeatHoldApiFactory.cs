using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace SeatHold.IntegrationTests.Fixtures;

/// <summary>
/// Test web application factory wired to Testcontainers SQL Server and optional Redis instances.
/// </summary>
public sealed class SeatHoldApiFactory(
    string sqlServerConnectionString,
    string? redisConnectionString,
    int? holdSeconds = null)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var overrides = new Dictionary<string, string?>
            {
                ["ConnectionStrings:SqlServer"] = sqlServerConnectionString,
                ["ConnectionStrings:Redis"] = redisConnectionString ?? string.Empty
            };

            if (holdSeconds.HasValue)
            {
                overrides["Booking:HoldSeconds"] = holdSeconds.Value.ToString();
            }

            config.AddInMemoryCollection(overrides);
        });
    }
}
