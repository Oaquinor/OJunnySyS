using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class AuditLogServiceTests
{
    [TestMethod]
    public async Task RecordReportRead_NormalizesCorrelationAndPreservesOnlyFilterMetadata()
    {
        var repository = new RecordingAuditLogRepository();
        var service = new AuditLogService(repository);
        var request = new ReportReadRequest(ReportExportType.Sales, new DateOnly(2026, 11, 1),
            new DateOnly(2026, 11, 30), HasWarehouseFilter: true, HasSellerFilter: true,
            HasDocumentFilter: true, CorrelationId: "  trace-id  ");

        await service.RecordReportReadAsync(request);

        Assert.AreEqual(request with { CorrelationId = "trace-id" }, repository.ReportRead);
    }

    [TestMethod]
    public async Task RecordReportRead_RejectsInvalidRangeAndUnknownType()
    {
        var service = new AuditLogService(new RecordingAuditLogRepository());
        var date = new DateOnly(2026, 11, 1);

        await Assert.ThrowsExactlyAsync<DomainException>(() => service.RecordReportReadAsync(
            new ReportReadRequest(ReportExportType.Sales, date.AddDays(1), date)));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.RecordReportReadAsync(
            new ReportReadRequest((ReportExportType)999, date, date)));
    }

    [TestMethod]
    public async Task RecordSaleReceiptRead_RequiresSaleAndNormalizesCorrelation()
    {
        var repository = new RecordingAuditLogRepository();
        var service = new AuditLogService(repository);
        var saleId = Guid.NewGuid();

        await service.RecordSaleReceiptReadAsync(new SaleReceiptReadRequest(saleId, " receipt-trace "));

        Assert.AreEqual(new SaleReceiptReadRequest(saleId, "receipt-trace"), repository.SaleReceiptRead);
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.RecordSaleReceiptReadAsync(new SaleReceiptReadRequest(Guid.Empty)));
    }

    [TestMethod]
    public async Task RecordSensitiveRead_RequiresKnownResourceAndNormalizesCorrelation()
    {
        var repository = new RecordingAuditLogRepository();
        var service = new AuditLogService(repository);
        var request = new SensitiveReadRequest(Guid.NewGuid(), SensitiveReadKind.IncomingFiscalDocument, " trace ");

        await service.RecordSensitiveReadAsync(request);

        Assert.AreEqual(request with { CorrelationId = "trace" }, repository.SensitiveRead);
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.RecordSensitiveReadAsync(
            new SensitiveReadRequest(Guid.Empty, SensitiveReadKind.IncomingFiscalDocument)));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.RecordSensitiveReadAsync(
            new SensitiveReadRequest(Guid.NewGuid(), (SensitiveReadKind)999)));
    }

    private sealed class RecordingAuditLogRepository : IAuditLogRepository
    {
        public ReportReadRequest? ReportRead { get; private set; }
        public SaleReceiptReadRequest? SaleReceiptRead { get; private set; }
        public SensitiveReadRequest? SensitiveRead { get; private set; }

        public Task RecordReportReadAsync(ReportReadRequest request, CancellationToken cancellationToken = default)
        {
            ReportRead = request;
            return Task.CompletedTask;
        }

        public Task RecordSaleReceiptReadAsync(SaleReceiptReadRequest request, CancellationToken cancellationToken = default)
        {
            SaleReceiptRead = request;
            return Task.CompletedTask;
        }

        public Task RecordSensitiveReadAsync(SensitiveReadRequest request, CancellationToken cancellationToken = default)
        {
            SensitiveRead = request;
            return Task.CompletedTask;
        }

        public Task<AuditLogPageDto> GetPageAsync(AuditLogFilter filter, CancellationToken cancellationToken = default) =>
            Task.FromResult(new AuditLogPageDto([], filter.Page, filter.PageSize, 0));
        public Task RecordReportExportAsync(ReportExportRequest request, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RecordPrivateAttachmentReadAsync(PrivateAttachmentReadRequest request, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RecordCustomerStatementReadAsync(CustomerStatementReadRequest request, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<AuditLogPageDto> GetReportExportPageAsync(int page, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult(new AuditLogPageDto([], page, pageSize, 0));
    }
}
