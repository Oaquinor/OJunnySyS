using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IAuditLogRepository
{
    Task<AuditLogPageDto> GetPageAsync(AuditLogFilter filter, CancellationToken cancellationToken = default);
}
