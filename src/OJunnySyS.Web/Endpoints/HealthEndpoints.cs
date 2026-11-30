using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace OJunnySyS.Web.Endpoints;

public static class HealthEndpoints
{
    public static void MapOJunnySySHealthEndpoints(this WebApplication app)
    {
        app.MapGet("/health/live", () => Results.Text("alive"))
            .AllowAnonymous()
            .ExcludeFromDescription();

        app.MapGet("/health/ready", async (HealthCheckService healthChecks, HttpContext context) =>
            {
                var report = await healthChecks.CheckHealthAsync(
                    check => check.Tags.Contains("ready"), context.RequestAborted);
                context.Response.StatusCode = report.Status == HealthStatus.Healthy
                    ? StatusCodes.Status200OK
                    : StatusCodes.Status503ServiceUnavailable;
                return Results.Text(report.Status == HealthStatus.Healthy ? "ready" : "unavailable");
            })
            .AllowAnonymous()
            .ExcludeFromDescription();
    }
}
