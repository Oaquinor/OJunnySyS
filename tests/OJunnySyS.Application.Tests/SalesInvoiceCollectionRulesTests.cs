using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class SalesInvoiceCollectionRulesTests
{
    private static CustomerReceiptRequest Receipt(decimal amount = 20m) => new(Guid.NewGuid(), amount, Guid.NewGuid(), null, "MAIN");

    [TestMethod]
    public void Collection_RejectsAmbiguousRepeatedInvalidAndExcessivePayments()
    {
        var first = Receipt(); var second = Receipt(30m);
        Assert.AreEqual(2, SalesInvoiceCollectionRules.Validate(null, [first, second], "MAIN", 50m).Count);
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceCollectionRules.Validate(first, [second], "MAIN"));
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceCollectionRules.Validate(null, [], "MAIN"));
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceCollectionRules.Validate(null, [first, second with { PaymentMethodId = first.PaymentMethodId }], "MAIN"));
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceCollectionRules.Validate(null, [first, second with { IdempotencyKey = first.IdempotencyKey }], "MAIN"));
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceCollectionRules.Validate(null, [Receipt(1.001m)], "MAIN"));
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceCollectionRules.Validate(null, [Receipt(0m)], "MAIN"));
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceCollectionRules.Validate(null, [first with { RegisterCode = "OTHER" }], "MAIN"));
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceCollectionRules.Validate(null, [first, second], "MAIN", 49m));
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceCollectionRules.Validate(null, [Receipt(decimal.MaxValue), Receipt(decimal.MaxValue)], "MAIN"));
        Assert.ThrowsExactly<DomainException>(() => SalesInvoiceCollectionRules.Validate(null, Enumerable.Range(0, 11).Select(_ => Receipt()).ToArray(), "MAIN"));
    }
}
