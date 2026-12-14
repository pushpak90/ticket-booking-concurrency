using Microsoft.Extensions.Diagnostics.HealthChecks;
using SeatHold.Infrastructure.Persistence;

namespace SeatHold.Api.HealthChecks;

/// <summary>
/// Verifies connectivity to the SQL Server database.
/// </summary>
public sealed class SqlServerHealthCheck(SeatHoldDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Cannot connect to SQL Server.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("SQL Server health check failed.", ex);
        }
    }
}
