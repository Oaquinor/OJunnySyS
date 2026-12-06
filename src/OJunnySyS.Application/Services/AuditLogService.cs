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

    public Task RecordReportReadAsync(ReportReadRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.IsDefined(request.Type)) throw new OJunnySyS.Domain.Common.DomainException("El tipo de reporte consultado no es válido.");
        if (request.From > request.To) throw new OJunnySyS.Domain.Common.DomainException("El período consultado no es válido.");
        var correlationId = request.CorrelationId?.Trim();
        return repository.RecordReportReadAsync(request with
        {
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId[..Math.Min(64, correlationId.Length)]
        }, cancellationToken);
    }

    public Task RecordPrivateAttachmentReadAsync(PrivateAttachmentReadRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.AttachmentId == Guid.Empty || !Enum.IsDefined(request.Kind))
            throw new OJunnySyS.Domain.Common.DomainException("El acceso al comprobante privado no es válido.");
        var correlationId = request.CorrelationId?.Trim();
        return repository.RecordPrivateAttachmentReadAsync(request with
        {
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId[..Math.Min(64, correlationId.Length)]
        }, cancellationToken);
    }

    public Task RecordCustomerStatementReadAsync(CustomerStatementReadRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.CustomerId == Guid.Empty || request.From > request.To)
            throw new OJunnySyS.Domain.Common.DomainException("La consulta del estado de cuenta no es válida.");
        var correlationId = request.CorrelationId?.Trim();
        return repository.RecordCustomerStatementReadAsync(request with
        {
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId[..Math.Min(64, correlationId.Length)]
        }, cancellationToken);
    }

    public Task RecordSaleReceiptReadAsync(SaleReceiptReadRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.SaleId == Guid.Empty) throw new OJunnySyS.Domain.Common.DomainException("La lectura del recibo no es válida.");
        var correlationId = request.CorrelationId?.Trim();
        return repository.RecordSaleReceiptReadAsync(request with
        {
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId[..Math.Min(64, correlationId.Length)]
        }, cancellationToken);
    }

    public Task RecordSensitiveReadAsync(SensitiveReadRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.RecordId == Guid.Empty || !Enum.IsDefined(request.Kind))
            throw new OJunnySyS.Domain.Common.DomainException("La lectura fiscal protegida no es válida.");
        var correlationId = request.CorrelationId?.Trim();
        return repository.RecordSensitiveReadAsync(request with
        {
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId[..Math.Min(64, correlationId.Length)]
        }, cancellationToken);
    }

    public Task<AuditLogPageDto> GetReportExportPageAsync(int page = 1, int pageSize = 50, CancellationToken cancellationToken = default) =>
        repository.GetReportExportPageAsync(Math.Max(1, page), Math.Clamp(pageSize, 10, 100), cancellationToken);
}
