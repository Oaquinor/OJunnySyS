using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Abstractions;

public sealed record ReceiptHistoryItem(Guid Id, string Number, Guid SaleId, string Invoice, string Customer,
    decimal Amount, string Method, string? Reference, DateTimeOffset Date, Guid? EntryId, string? EntryNumber,
    Guid? Reverses, string? OriginalNumber, bool CanReverse);

public interface IReceivablesRepository
{
    Task<IReadOnlyList<ReceiptHistoryItem>> HistoryAsync(Guid actor, CancellationToken ct);
    Task<string> ReverseCashAsync(Guid receiptId, Guid actor, string reason, CancellationToken ct);
    Task<ReceivablesAgingPageData> GetOpenReceivablesPageAsync(DateOnly asOfDate, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<Sale> RecordCustomerReceiptAsync(Guid saleId, Guid actorId, CustomerReceiptRequest request, CancellationToken cancellationToken = default);
}
