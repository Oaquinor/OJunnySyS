using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;
namespace OJunnySyS.Application.Tests;
[TestClass]
public sealed class SalesInvoiceManualPriceTests
{
    [TestMethod]
    public void ManualPriceRulesRejectInvalidOrUnrelatedPrices()
    {
        var id = Guid.NewGuid(); var input = new PrepareSalesInvoiceRequest(Guid.NewGuid(), "MAIN", new DateOnly(2027,1,1), [new CheckoutLine(id, 1.5m)]);
        var price = new SalesInvoiceManualPrice(id, 0m, "  Promoción autorizada  ", "DOP");
        Assert.AreEqual("Promoción autorizada", SalesInvoiceManualPriceRules.Validate(input with { ManualPrices = [price] })[id].Reason);
        foreach (var invalid in new[] { price with { UnitPrice = -1m }, price with { UnitPrice = 1.001m }, price with { UnitPrice = 10000000000m }, price with { Reason = " " }, price with { CurrencyCode = "US" }, price with { ProductId = Guid.NewGuid() } })
            Assert.ThrowsExactly<DomainException>(() => SalesInvoiceManualPriceRules.Validate(input with { ManualPrices = [invalid] }));
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceManualPriceRules.Validate(input with { ManualPrices = [price,price] }));
    }
    [TestMethod]
    public void ReviewHashIncludesReferenceReasonCurrencyAndDecimalQuantity()
    {
        var id = Guid.NewGuid();
        SaleLine Line(decimal catalog = 100, string reason = "Acuerdo", string currency = "DOP") => new(id,"A","Artículo",80m,1.5m,.18m,catalogUnitPrice:catalog,manualPriceReason:reason,manualPriceCurrency:currency);
        var hash=SalesInvoicePricing.Version([Line()]);
        Assert.AreEqual(hash,SalesInvoicePricing.Version([Line(100.00m," Acuerdo ")]));
        Assert.AreNotEqual(hash,SalesInvoicePricing.Version([Line(101)]));
        Assert.AreNotEqual(hash,SalesInvoicePricing.Version([Line(reason:"Otro")])) ;
        Assert.AreNotEqual(hash,SalesInvoicePricing.Version([Line(currency:"USD")]));
        Assert.AreNotEqual(hash,SalesInvoicePricing.Version([new SaleLine(id,"A","Artículo",80m,1.5m,.18m)]));
        Assert.ThrowsExactly<DomainException>(() => new SaleLine(id,"A","Artículo",80m,1m,catalogUnitPrice:100m));
    }
}
