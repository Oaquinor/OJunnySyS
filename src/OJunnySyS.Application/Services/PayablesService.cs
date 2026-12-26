using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class PayablesService(IPayablesRepository repository, IBusinessClock clock)
{
    public Task<PayablesAgingReport> GetAgingAsync(DateOnly? asOfDate = null, CancellationToken cancellationToken = default) =>
        GetAgingPageAsync(asOfDate, page: 1, pageSize: 100, cancellationToken);

    public async Task<SupplierStatementReport> GetSupplierStatementAsync(Guid supplierId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        if (supplierId == Guid.Empty) throw new DomainException("Selecciona un proveedor para generar su estado de cuenta.");
        if (from > to) throw new DomainException("La fecha inicial debe ser anterior o igual a la fecha final.");
        var (startUtc, endUtc) = clock.GetUtcRange(from, to);
        var data = await repository.GetSupplierStatementDataAsync(supplierId, startUtc, endUtc, cancellationToken);
        return SupplierStatementBuilder.Build(supplierId, data.SupplierName, from, to, data);
    }

    public async Task<PayablesAgingReport> GetAgingPageAsync(DateOnly? asOfDate, int page, int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var asOf = asOfDate ?? DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        var size = Math.Clamp(pageSize, 1, 100);
        var pageData = await repository.GetOpenPayablesPageAsync(asOf, page, size, cancellationToken);
        var summary = pageData.Summary;
        var items = pageData.Items.Select(item =>
        {
            var daysPastDue = item.DueDate is { } due ? Math.Max(0, asOf.DayNumber - due.DayNumber) : 0;
            var bucket = item.DueDate is null ? PayableAgingBucket.NoDueDate
                : daysPastDue == 0 ? PayableAgingBucket.Current
                : daysPastDue <= 30 ? PayableAgingBucket.Days1To30
                : daysPastDue <= 60 ? PayableAgingBucket.Days31To60
                : daysPastDue <= 90 ? PayableAgingBucket.Days61To90
                : PayableAgingBucket.Over90Days;
            return new PayableAgingLineDto(item.PurchaseOrderId, item.Number, item.SupplierName, item.Reference, item.DueDate,
                item.Total, item.AmountPaid, item.BalanceDue, daysPastDue, bucket, item.SupplierInvoiceId, item.InvoiceNumber,
                item.CreditAmount);
        }).ToArray();
        return new PayablesAgingReport(asOf, summary.OpenItems, summary.TotalBalance, summary.Bands, items, pageData.Page,
            pageData.PageSize, summary.GoodsReceivedNotInvoicedItems, summary.GoodsReceivedNotInvoicedBalance);
    }
}
