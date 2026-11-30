namespace OJunnySyS.Application.Contracts;

public sealed record PriceListDto(Guid Id, string Name, string? Description, bool IsActive, long Revision, int OverrideCount);
public sealed record PriceListProductDto(Guid ProductId, string Sku, string Name, decimal BasePrice, decimal EffectivePrice, decimal? OverridePrice);
public sealed record CreatePriceListRequest(string Name, string? Description = null);
public sealed record UpdatePriceListRequest(string Name, string? Description, long ExpectedRevision);
public sealed record SetPriceListActiveRequest(bool IsActive, long ExpectedRevision);
public sealed record SetProductPriceRequest(decimal UnitPrice, long ExpectedRevision);
public sealed record RemoveProductPriceRequest(long ExpectedRevision);
public sealed record PagedPriceListProductsDto(Guid PriceListId, string PriceListName, IReadOnlyList<PriceListProductDto> Items, int Page, int PageSize, int TotalCount);
