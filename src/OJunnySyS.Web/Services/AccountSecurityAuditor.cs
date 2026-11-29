using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Web.Services;

/// <summary>Writes best-effort account security events without persisting credentials or request identifiers.</summary>
public sealed class AccountSecurityAuditor(
    IDbContextFactory<StoreDbContext> contextFactory,
    ILogger<AccountSecurityAuditor> logger)
{
    public async Task WriteAsync(Guid tenantId, Guid? actorUserId, Guid subjectUserId, string eventCode,
        string result, string? screen, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || subjectUserId == Guid.Empty) return;
        try
        {
            await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
            db.CurrentTenantId = tenantId;
            db.CurrentUserId = actorUserId;
            db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, actorUserId, subjectUserId,
                AuditAction.SecurityEvent, "Identity", screen, "Account", subjectUserId,
                DateTimeOffset.UtcNow, result, null, eventCode,
                System.Diagnostics.Activity.Current?.TraceId.ToString(), null, null));
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "No se pudo guardar el evento de seguridad {EventCode} para la empresa {TenantId}.", eventCode, tenantId);
        }
    }
}
