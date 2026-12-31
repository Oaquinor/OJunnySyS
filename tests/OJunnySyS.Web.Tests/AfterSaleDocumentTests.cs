using Microsoft.AspNetCore.Authorization;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Web.Components.Pages;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class AfterSaleDocumentTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();
    private static readonly DateOnly Day = new(2026, 1, 2);
    private static readonly TenantBusinessSettingsDto Company = new("Tienda", "demo", "UTC", "DOP", 0,
        "Demo", "", "", "", "", "", "", "", 80, true, true, true, "classic", false, "modern", 12, 0, 0, true, true);

    private static SaleReceiptDto Sale() => new(Guid.NewGuid(), "V-01", "Persona", 40, 0, 0, 40,
        PaymentMethod.Cash, SaleStatus.Completed, DateTimeOffset.UtcNow, "MAIN",
        [new(A, "X", "Mismo artículo", 2, 10, 20), new(B, "X", "Mismo artículo", 2, 10, 20)],
        Returns: [new(Guid.NewGuid(), "R-1", 10, 0, 10, 0, 10, DateTimeOffset.UtcNow,
            [new(A, "X", "Mismo artículo", 1, 10, 0, 10, 0)]),
            new(Guid.NewGuid(), "R-2", 12, 0, 12, 0, 12, DateTimeOffset.UtcNow,
            [new(A, "X", "Mismo artículo", 1, 10, 0, 10, 0), new(B, "X", "Mismo artículo", 0.2m, 10, 0, 2, 0)])]);

    [TestMethod]
    public void ReturnsFollowTheLineEvenWhenSkuIsRepeated()
    {
        var sale = Sale();
        Assert.AreEqual(new AfterSaleItem(B, 2, "Mismo artículo", "X", 1.8m), AfterSaleDocument.Eligible(sale).Single());
        Assert.AreEqual(0, AfterSaleDocument.Eligible(sale with { Status = SaleStatus.Voided }).Length);
    }

    [TestMethod]
    public void GiftAndBranchPrivacySuppressBuyer()
    {
        var sale = Sale();
        Assert.IsNull(AfterSaleDocument.From(sale, Company, Day, true).Customer);
        var branch = sale with { BranchPrintDetails = new("Sucursal", null, null, null, null, null,
            new(ShowCustomer:false, ShowSku:false)) };
        var result = AfterSaleDocument.From(branch, Company, Day);
        Assert.IsNull(result.Customer);
        Assert.IsNull(result.Items.Single().Sku);
        Assert.AreEqual("Sucursal", result.Issuer);
    }

    [TestMethod]
    public void GiftRequiresOneOrMoreValidQuantities()
    {
        var doc = AfterSaleDocument.From(Sale(), Company, Day, true);
        foreach (var qty in new[] { -1m, 0m, 1.8001m, 0.00001m })
            Assert.IsNotNull(doc.ValidateGift(new Dictionary<Guid,decimal> { [B] = qty }));
        Assert.IsNotNull(doc.ValidateGift(new Dictionary<Guid,decimal> { [A] = 1 }));
        Assert.IsNull(doc.ValidateGift(new Dictionary<Guid,decimal> { [B] = 1.8m }));
    }

    [TestMethod]
    public void WarrantyRequiresAvailableItemDateAndTermsAndOneUnitPerSerial()
    {
        var doc = AfterSaleDocument.From(Sale(), Company, Day);
        Assert.IsNotNull(doc.ValidateWarranty(A, 1, Day, "", "Serie"));
        Assert.IsNotNull(doc.ValidateWarranty(B, 1, Day.AddDays(-1), "", "Cobertura"));
        Assert.IsNotNull(doc.ValidateWarranty(B, 1, Day, "", "  "));
        Assert.IsNotNull(doc.ValidateWarranty(B, 1.5m, Day, "AB", "Cobertura"));
        Assert.IsNull(doc.ValidateWarranty(B, 1, Day, "AB", "Cobertura"));
    }

    [TestMethod]
    public void RecheckRejectsStaleReturnAndPrivacyChanges()
    {
        var sale = Sale();
        var doc = AfterSaleDocument.From(sale, Company, Day);
        Assert.IsTrue(doc.Matches(AfterSaleDocument.From(sale, Company, Day)));
        Assert.IsFalse(doc.Matches(AfterSaleDocument.From(sale with { Returns = null }, Company, Day)));
        Assert.IsFalse(doc.Matches(AfterSaleDocument.From(sale, Company with { ReceiptShowCustomer = false }, Day)));
        Assert.IsFalse(doc.Matches(AfterSaleDocument.From(Sale(), Company, Day)));
    }

    [TestMethod]
    public void IssuingRequiresBothReadAndInvoicePolicy()
    {
        var policies = typeof(AfterSalePrint).GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .Cast<AuthorizeAttribute>().Select(a => a.Policy).ToArray();
        CollectionAssert.AreEquivalent(new[] { "SalesRead", "SalesInvoiceManage" }, policies);
    }

    [TestMethod]
    public void PriceComparisonUsesTheHistoricalTaxAndTheExactRemainder()
    {
        var sale = Sale() with { Lines = [new(A, "Y", "Fracción", 3m, 50m, 100m, 18m, 18m)],
            Returns = [new(Guid.NewGuid(), "R", 33.33m, 6m, 39.33m, 0, 39.33m, DateTimeOffset.UtcNow,
                [new(A, "Y", "Fracción", 1m, 50m, 18m, 33.33m, 6m)])] };
        var quantities = new Dictionary<Guid,decimal> { [A] = 1 };
        Assert.AreEqual(39.34m, ExchangeComparison.OriginalValue(sale, quantities));
        quantities[A] = 2;
        Assert.AreEqual(78.67m, ExchangeComparison.OriginalValue(sale, quantities));
        quantities[A] = 3;
        Assert.IsNull(ExchangeComparison.OriginalValue(sale, quantities));
    }

    [TestMethod]
    public void ComparisonIsSignedAndDoesNotAssumeSettlement()
    {
        Assert.AreEqual(-20m, ExchangeComparison.Difference(100m, 80m));
        Assert.AreEqual(0m, ExchangeComparison.Difference(100m, 100m));
        Assert.AreEqual(18.5m, ExchangeComparison.Difference(100m, 118.50m));
        Assert.IsNull(ExchangeComparison.Difference(null, 80m));
        Assert.IsNull(ExchangeComparison.Difference(100m, -1m));
        Assert.IsNull(ExchangeComparison.Difference(100m, 3.456m));
    }
}
