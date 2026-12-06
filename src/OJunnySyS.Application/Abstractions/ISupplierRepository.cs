using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Abstractions;

public interface ISupplierRepository
{
    Task<IReadOnlyList<Supplier>> SearchSuppliersAsync(string? query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Supplier>> GetSuppliersPageAsync(string? query, bool includeInactive, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<int> CountSuppliersAsync(string? query, bool includeInactive, CancellationToken cancellationToken = default);
    Task<Supplier?> GetSupplierAsync(Guid supplierId, CancellationToken cancellationToken = default);
    Task<SupplierCatalogSummaryDto> GetSupplierCatalogSummaryAsync(CancellationToken cancellationToken = default);
    Task<Supplier> CreateSupplierAsync(CreateSupplierRequest request, CancellationToken cancellationToken = default);
    Task<Supplier> UpdateSupplierAsync(Guid supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken = default);
    Task<Supplier> DeactivateSupplierAsync(Guid supplierId, long expectedRevision, CancellationToken cancellationToken = default);
    Task<Supplier> SetSupplierActiveAsync(Guid supplierId, SetSupplierActiveRequest request, CancellationToken cancellationToken = default);
}
