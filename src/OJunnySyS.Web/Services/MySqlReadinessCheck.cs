using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Web.Services;

public sealed class MySqlReadinessCheck(
    IDbContextFactory<StoreDbContext> contextFactory,
    ILogger<MySqlReadinessCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("MySQL is unavailable.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "MySQL readiness probe failed.");
            return HealthCheckResult.Unhealthy("MySQL is unavailable.");
        }
    }
}
