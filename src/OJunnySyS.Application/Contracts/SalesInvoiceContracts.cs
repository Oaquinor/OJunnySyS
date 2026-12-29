using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Contracts;

public sealed record PrepareSalesInvoiceRequest(Guid CustomerId, string RegisterCode, DateOnly DueDate,
    IReadOnlyCollection<CheckoutLine> Lines, Guid? SellerUserId = null, Guid? PriceListId = null, string? FiscalNcfType = null, IReadOnlyList<SalesInvoiceManualPrice>? ManualPrices = null);
public sealed record SalesInvoiceManualPrice(Guid ProductId, decimal UnitPrice, string Reason, string CurrencyCode);
public sealed record IssueSalesInvoiceRequest(Guid IdempotencyKey, PrepareSalesInvoiceRequest Invoice, string ExpectedPricingVersion, Guid? DraftId = null, long? ExpectedDraftRevision = null, CustomerReceiptRequest? InitialReceipt = null, IReadOnlyList<CustomerReceiptRequest>? InitialReceipts = null);
public sealed record SalesInvoicePreviewLine(Guid ProductId, string Sku, string Name, decimal Quantity, decimal UnitPrice,
    decimal TaxRate, decimal Subtotal, decimal TaxAmount, decimal Total, decimal DiscountPercent = 0m, decimal DiscountAmount = 0m, decimal? CatalogUnitPrice = null, string? ManualPriceReason = null, string? ManualPriceCurrency = null);
public sealed record SalesInvoicePreview(string CustomerName, string RegisterName, string WarehouseName,
    IReadOnlyList<SalesInvoicePreviewLine> Lines, decimal Subtotal, decimal TaxAmount, decimal Total, string PricingVersion);

public static class SalesInvoicePricing
{
    public static string Version(IEnumerable<SaleLine> lines)
    {
        var ordered = lines.OrderBy(x => x.ProductId).ToArray();
        var standard = Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(ordered.Select(line => new {
            line.ProductId, line.Sku, line.ProductName,
            Quantity = line.Quantity.ToString("G29", CultureInfo.InvariantCulture), line.DgiiTaxIndicator,
            Price = line.UnitPrice.ToString("G29", CultureInfo.InvariantCulture),
            Tax = line.TaxRate.ToString("G29", CultureInfo.InvariantCulture),
            Discount = line.DiscountPercent.ToString("G29", CultureInfo.InvariantCulture)
        }))));
        var manual = ordered.Where(x => x.CatalogUnitPrice is not null).Select(x => new { x.ProductId,
            Catalog = x.CatalogUnitPrice!.Value.ToString("G29", CultureInfo.InvariantCulture), x.ManualPriceReason, x.ManualPriceCurrency }).ToArray();
        return manual.Length == 0 ? standard : Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(standard + JsonSerializer.Serialize(manual))));
    }
}

public sealed record SaveSalesInvoiceDraftRequest(string Title, PrepareSalesInvoiceRequest Invoice, long? ExpectedRevision = null);
public sealed record SalesInvoiceDraftDto(Guid Id, string Title, PrepareSalesInvoiceRequest Invoice, long Revision,
    SalesInvoiceDraftStatus Status, Guid? IssuedSaleId, DateTimeOffset CreatedAtUtc, string? CustomerName = null, IReadOnlyList<SalesInvoiceDraftItem>? Items = null);
public sealed record SalesInvoiceDraftItem(Guid ProductId, string Sku, string Name, decimal Quantity, decimal DiscountPercent = 0m);

public sealed record CancelSalesInvoiceDraftRequest(long ExpectedRevision);
