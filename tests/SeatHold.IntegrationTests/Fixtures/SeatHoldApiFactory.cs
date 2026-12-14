using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace SeatHold.IntegrationTests.Fixtures;

/// <summary>
/// Test web application factory wired to Testcontainers SQL Server and Redis instances.
/// </summary>
public sealed class SeatHoldApiFactory(
    string sqlServerConnectionString,
    string? redisConnectionString)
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
            config.AddInMemoryCollection(overrides);
        });
    }
}
