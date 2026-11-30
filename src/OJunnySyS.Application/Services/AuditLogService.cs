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

    public Task RecordReportExportAsync(ReportExportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.IsDefined(request.Type)) throw new OJunnySyS.Domain.Common.DomainException("El tipo de reporte exportado no es válido.");
        if (request.From > request.To) throw new OJunnySyS.Domain.Common.DomainException("El período exportado no es válido.");
        return repository.RecordReportExportAsync(request, cancellationToken);
    }

    public Task<AuditLogPageDto> GetReportExportPageAsync(int page = 1, int pageSize = 50, CancellationToken cancellationToken = default) =>
        repository.GetReportExportPageAsync(Math.Max(1, page), Math.Clamp(pageSize, 10, 100), cancellationToken);
}
