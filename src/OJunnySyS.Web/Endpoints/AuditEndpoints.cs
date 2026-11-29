using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Audit;

namespace OJunnySyS.Web.Endpoints;

public static class AuditEndpoints
{
    public static void MapAuditEndpoints(this WebApplication app)
    {
        app.MapGroup("/api/v1/audit-log").RequireAuthorization("AuditRead")
            .MapGet("/", async (int? page, int? pageSize, string? entityType, AuditAction? action,
                Guid? actorUserId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
                AuditLogService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.GetPageAsync(new AuditLogFilter(page ?? 1, pageSize ?? 50,
                    entityType, action, actorUserId, fromUtc, toUtc), cancellationToken)));
    }
}
