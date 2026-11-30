using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;

namespace OJunnySyS.Application.Abstractions;

public interface IPriceListRepository
{
    Task<IReadOnlyList<PriceListDto>> GetAsync(bool includeInactive, CancellationToken cancellationToken = default);
    Task<PagedPriceListProductsDto> GetProductsAsync(Guid priceListId, string? query, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<PriceListDto> CreateAsync(CreatePriceListRequest request, CancellationToken cancellationToken = default);
    Task<PriceListDto> UpdateAsync(Guid id, UpdatePriceListRequest request, CancellationToken cancellationToken = default);
    Task<PriceListDto> SetActiveAsync(Guid id, SetPriceListActiveRequest request, CancellationToken cancellationToken = default);
    Task<PriceListDto> SetProductPriceAsync(Guid priceListId, Guid productId, SetProductPriceRequest request, CancellationToken cancellationToken = default);
    Task<PriceListDto> RemoveProductPriceAsync(Guid priceListId, Guid productId, RemoveProductPriceRequest request, CancellationToken cancellationToken = default);
}
