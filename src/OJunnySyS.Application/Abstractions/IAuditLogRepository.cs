using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IAuditLogRepository
{
    Task<AuditLogPageDto> GetPageAsync(AuditLogFilter filter, CancellationToken cancellationToken = default);
    Task RecordReportExportAsync(ReportExportRequest request, CancellationToken cancellationToken = default);
    Task RecordReportReadAsync(ReportReadRequest request, CancellationToken cancellationToken = default);
    Task RecordPrivateAttachmentReadAsync(PrivateAttachmentReadRequest request, CancellationToken cancellationToken = default);
    Task RecordCustomerStatementReadAsync(CustomerStatementReadRequest request, CancellationToken cancellationToken = default);
    Task RecordSaleReceiptReadAsync(SaleReceiptReadRequest request, CancellationToken cancellationToken = default);
    Task RecordSensitiveReadAsync(SensitiveReadRequest request, CancellationToken cancellationToken = default);
    Task<AuditLogPageDto> GetReportExportPageAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}
