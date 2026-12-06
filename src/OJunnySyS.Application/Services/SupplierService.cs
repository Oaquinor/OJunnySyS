using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Services;

public sealed class SupplierService(ISupplierRepository repository)
{
    public async Task<IReadOnlyList<SupplierDto>> SearchAsync(string? query, CancellationToken cancellationToken = default) =>
        (await repository.SearchSuppliersAsync(query, cancellationToken)).Select(Map).ToArray();

    public async Task<PagedResult<SupplierDto>> GetPageAsync(string? query, bool includeInactive, int page, int pageSize = 25, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await repository.CountSuppliersAsync(query, includeInactive, cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);
        var suppliers = await repository.GetSuppliersPageAsync(query, includeInactive, page, pageSize, cancellationToken);
        return new PagedResult<SupplierDto>(suppliers.Select(Map).ToArray(), page, pageSize, total);
    }

    public Task<SupplierCatalogSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default) =>
        repository.GetSupplierCatalogSummaryAsync(cancellationToken);

    public async Task<SupplierDto?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await repository.GetSupplierAsync(id, cancellationToken) is { } supplier ? Map(supplier) : null;

    public async Task<SupplierDto> CreateAsync(CreateSupplierRequest request, CancellationToken cancellationToken = default) =>
        Map(await repository.CreateSupplierAsync(request, cancellationToken));

    public async Task<SupplierDto> UpdateAsync(Guid id, UpdateSupplierRequest request, CancellationToken cancellationToken = default) =>
        Map(await repository.UpdateSupplierAsync(id, request, cancellationToken));

    public async Task<SupplierDto> DeactivateAsync(Guid id, long expectedRevision, CancellationToken cancellationToken = default) =>
        Map(await repository.DeactivateSupplierAsync(id, expectedRevision, cancellationToken));

    public async Task<SupplierDto> SetActiveAsync(Guid id, SetSupplierActiveRequest request, CancellationToken cancellationToken = default) =>
        Map(await repository.SetSupplierActiveAsync(id, request, cancellationToken));

    private static SupplierDto Map(Supplier supplier) => new(supplier.Id, supplier.Name, supplier.TaxIdentifier,
        supplier.Email, supplier.Phone, supplier.Notes, supplier.Revision, supplier.IsActive);
}
