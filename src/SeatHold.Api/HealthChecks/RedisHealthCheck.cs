using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace SeatHold.Api.HealthChecks;

/// <summary>
/// Verifies connectivity to Redis when configured, or reports fallback mode when omitted.
/// </summary>
public sealed class RedisHealthCheck(IConnectionMultiplexer? redis = null) : IHealthCheck
{
    public const string NotConfiguredKey = "notConfigured";

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (redis is null)
        {
            var data = new Dictionary<string, object> { [NotConfiguredKey] = true };
            return HealthCheckResult.Healthy(
                "Redis is not configured; using SQL Server hold fallback.",
                data);
        }

        try
        {
            await redis.GetDatabase().PingAsync();
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Redis health check failed.", ex);
        }
    }
}
