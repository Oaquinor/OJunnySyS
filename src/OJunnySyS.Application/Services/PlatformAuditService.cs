using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class PlatformAuditService(IPlatformAuditRepository repository, ITenantContext tenantContext)
{
    public Task RecordReadAsync(string eventCode, string resourceType, string? correlationId,
        CancellationToken cancellationToken = default)
    {
        if (tenantContext.CurrentUserId is not { } actorId || actorId == Guid.Empty)
            throw new DomainException("No se pudo identificar al usuario de plataforma para auditar el acceso.");

        var auditEvent = new PlatformAuditEvent(actorId, eventCode, resourceType,
            DateTimeOffset.UtcNow, correlationId);
        return repository.RecordAsync(auditEvent, cancellationToken);
    }
}
