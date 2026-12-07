using OJunnySyS.Domain.Audit;

namespace OJunnySyS.Application.Abstractions;

public interface IPlatformAuditRepository
{
    Task RecordAsync(PlatformAuditEvent auditEvent, CancellationToken cancellationToken = default);
}
