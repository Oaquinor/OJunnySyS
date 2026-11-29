using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Abstractions;

public interface ISupplierAdvanceRepository
{
    Task<IReadOnlyList<SupplierAdvanceBalanceDto>> GetAvailableAsync(string? search, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierCreditInvoiceOptionDto>> GetOpenInvoicesForSupplierAsync(Guid supplierId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierAdvanceApplicationHistoryDto>> GetRecentApplicationsAsync(int limit, CancellationToken cancellationToken = default);
    Task<SupplierAdvance> RegisterAsync(CreateSupplierAdvanceRequest request, Guid actorId, DateOnly today, CancellationToken cancellationToken = default);
    Task<SupplierAdvanceApplication> ApplyAsync(CreateSupplierAdvanceApplicationRequest request, Guid actorId, DateOnly today, CancellationToken cancellationToken = default);
}
