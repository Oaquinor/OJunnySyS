using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Services;

public sealed class AuditLogService(IAuditLogRepository repository)
{
    public Task<AuditLogPageDto> GetPageAsync(AuditLogFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 10, 100);
        var entityType = string.IsNullOrWhiteSpace(filter.EntityType) ? null : filter.EntityType.Trim()[..Math.Min(120, filter.EntityType.Trim().Length)];
        var from = filter.FromUtc?.ToUniversalTime();
        var to = filter.ToUtc?.ToUniversalTime();
        if (from is not null && to is not null && from > to) (from, to) = (to, from);
        return repository.GetPageAsync(filter with { Page = page, PageSize = pageSize, EntityType = entityType, FromUtc = from, ToUtc = to }, cancellationToken);
    }
}
