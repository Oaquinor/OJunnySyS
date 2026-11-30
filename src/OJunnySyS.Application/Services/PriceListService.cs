using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Services;

public sealed class PriceListService(IPriceListRepository repository)
{
    public Task<IReadOnlyList<PriceListDto>> GetAsync(bool includeInactive = false, CancellationToken ct = default) =>
        repository.GetAsync(includeInactive, ct);

    public Task<PagedPriceListProductsDto> GetProductsAsync(Guid id, string? query, int page = 1, int pageSize = 25, CancellationToken ct = default) =>
        repository.GetProductsAsync(id, query, Math.Clamp(page, 1, 100000), Math.Clamp(pageSize, 1, 100), ct);

    public Task<PriceListDto> CreateAsync(CreatePriceListRequest request, CancellationToken ct = default) => repository.CreateAsync(request, ct);
    public Task<PriceListDto> UpdateAsync(Guid id, UpdatePriceListRequest request, CancellationToken ct = default) => repository.UpdateAsync(id, request, ct);
    public Task<PriceListDto> SetActiveAsync(Guid id, SetPriceListActiveRequest request, CancellationToken ct = default) => repository.SetActiveAsync(id, request, ct);
    public Task<PriceListDto> SetProductPriceAsync(Guid listId, Guid productId, SetProductPriceRequest request, CancellationToken ct = default) => repository.SetProductPriceAsync(listId, productId, request, ct);
    public Task<PriceListDto> RemoveProductPriceAsync(Guid listId, Guid productId, RemoveProductPriceRequest request, CancellationToken ct = default) => repository.RemoveProductPriceAsync(listId, productId, request, ct);
}
