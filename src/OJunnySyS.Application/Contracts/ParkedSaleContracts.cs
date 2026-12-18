using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Contracts;

public sealed record ParkedSaleLineRequest(Guid ProductId, decimal Quantity, decimal DiscountPercent = 0m);
public sealed record ParkSaleRequest(Guid IdempotencyKey, string RegisterCode, Guid? CustomerId, Guid? SellerUserId,
    IReadOnlyCollection<ParkedSaleLineRequest> Lines, int IntentSchemaVersion = 0, PaymentMethod? PaymentMethod = null,
    DateOnly? DueDate = null, Guid? PriceListId = null, string? FiscalNcfType = null);
public sealed record CancelParkedSaleRequest(long ExpectedRevision);
public sealed record ParkedSaleLineDto(Guid ProductId, string Sku, string ProductName, decimal Quantity, decimal DiscountPercent,
    decimal? UnitPriceSnapshot = null, decimal? TaxRateSnapshot = null);
public sealed record ParkedSaleDto(Guid Id, string RegisterCode, Guid CashierUserId, Guid? CustomerId, string CustomerName,
    Guid? SellerUserId, string? SellerName, ParkedSaleStatus Status, Guid? ConvertedSaleId, DateTimeOffset CreatedAtUtc,
    long Revision, IReadOnlyList<ParkedSaleLineDto> Lines, int IntentSchemaVersion = 0, Guid? PriceListId = null,
    string? PriceListName = null, long? PriceListRevision = null, PaymentMethod? PaymentMethod = null,
    DateOnly? DueDate = null, string? FiscalNcfType = null, decimal? EstimatedTotal = null);
