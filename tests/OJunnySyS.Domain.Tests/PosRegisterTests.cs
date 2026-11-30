using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Pos;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class PosRegisterTests
{
    [TestMethod]
    public void DefaultSeller_UsesOptimisticRevisionAndCanBeCleared()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        var sellerId = Guid.NewGuid();

        register.SetDefaultSeller(sellerId, register.Revision);

        Assert.AreEqual(sellerId, register.DefaultSellerUserId);
        Assert.AreEqual(1, register.Revision);
        Assert.Throws<ConcurrencyConflictException>(() => register.SetDefaultSeller(Guid.NewGuid(), 0));

        register.SetDefaultSeller(null, register.Revision);
        Assert.IsNull(register.DefaultSellerUserId);
        Assert.AreEqual(2, register.Revision);
    }

    [TestMethod]
    public void AuthorizedUsers_EmptyMeansEveryoneAndChangesUseOptimisticRevision()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        register.SetAuthorizedUsers([second, first], register.Revision);

        CollectionAssert.AreEquivalent(new[] { first, second }, register.AuthorizedUsers.Select(x => x.UserId).ToArray());
        Assert.AreEqual(1, register.Revision);
        Assert.Throws<ConcurrencyConflictException>(() => register.SetAuthorizedUsers([], 0));

        register.SetAuthorizedUsers([], register.Revision);
        Assert.AreEqual(0, register.AuthorizedUsers.Count);
        Assert.AreEqual(2, register.Revision);
    }

    [TestMethod]
    public void AuthorizedUsers_RejectsEmptyAndDuplicateIds()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        var userId = Guid.NewGuid();

        Assert.Throws<DomainException>(() => register.SetAuthorizedUsers([Guid.Empty], register.Revision));
        Assert.Throws<DomainException>(() => register.SetAuthorizedUsers([userId, userId], register.Revision));
        Assert.AreEqual(0, register.Revision);
    }

    [TestMethod]
    public void DefaultPriceList_UsesOptimisticRevisionAndCanReturnToGeneralPrice()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        var priceListId = Guid.NewGuid();

        register.SetDefaultPriceList(priceListId, register.Revision);

        Assert.AreEqual(priceListId, register.DefaultPriceListId);
        Assert.AreEqual(1, register.Revision);
        Assert.Throws<ConcurrencyConflictException>(() => register.SetDefaultPriceList(Guid.NewGuid(), 0));
        Assert.Throws<DomainException>(() => register.SetDefaultPriceList(Guid.Empty, register.Revision));

        register.SetDefaultPriceList(null, register.Revision);
        Assert.IsNull(register.DefaultPriceListId);
        Assert.AreEqual(2, register.Revision);
    }

    [TestMethod]
    public void DefaultPaymentMethod_UsesOptimisticRevisionAndCanReturnToCashFallback()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        var paymentMethodId = Guid.NewGuid();

        register.SetDefaultPaymentMethod(paymentMethodId, register.Revision);

        Assert.AreEqual(paymentMethodId, register.DefaultPaymentMethodId);
        Assert.AreEqual(1, register.Revision);
        Assert.Throws<ConcurrencyConflictException>(() => register.SetDefaultPaymentMethod(Guid.NewGuid(), 0));
        Assert.Throws<DomainException>(() => register.SetDefaultPaymentMethod(Guid.Empty, register.Revision));

        register.SetDefaultPaymentMethod(null, register.Revision);
        Assert.IsNull(register.DefaultPaymentMethodId);
        Assert.AreEqual(2, register.Revision);
    }

    [TestMethod]
    public void PaymentDestinations_ReplaceByMethodAndAdvanceRevision()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        var method = Guid.NewGuid();
        var bank = Guid.NewGuid();

        register.SetPaymentDestinations([(method, bank)], register.Revision);

        Assert.AreEqual(1, register.Revision);
        Assert.AreEqual(method, register.PaymentDestinations.Single().PaymentMethodId);
        Assert.AreEqual(bank, register.PaymentDestinations.Single().BankAccountId);
        Assert.Throws<DomainException>(() => register.SetPaymentDestinations([(method, bank), (method, Guid.NewGuid())], register.Revision));
        Assert.Throws<ConcurrencyConflictException>(() => register.SetPaymentDestinations([], 0));
        Assert.AreEqual(1, register.Revision);
    }

    [TestMethod]
    public void ReceiptDetails_AreTrimmedAndUseOptimisticRevision()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());

        register.SetReceiptDetails(" Sucursal Norte ", " 132456789 ", " 809-555-0101 ", " Av. Norte 123 ", " Gracias ", " Vuelve pronto ", register.Revision);

        Assert.AreEqual("Sucursal Norte", register.ReceiptLegalName);
        Assert.AreEqual("132456789", register.ReceiptTaxIdentifier);
        Assert.AreEqual("Av. Norte 123", register.ReceiptBusinessAddress);
        Assert.AreEqual(1, register.Revision);
        Assert.Throws<ConcurrencyConflictException>(() => register.SetReceiptDetails(null, null, null, null, null, null, 0));
        Assert.Throws<DomainException>(() => register.SetReceiptDetails(new string('x', 121), null, null, null, null, null, register.Revision));

        register.SetReceiptDetails("", "", "", "", "", "", register.Revision);
        Assert.IsNull(register.ReceiptLegalName);
        Assert.IsNull(register.ReceiptFooter);
        Assert.AreEqual(2, register.Revision);
    }

    [TestMethod]
    public void ReceiptLayout_ValidatesOverridesAndCanInheritCompanySettings()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        var layout = new PosReceiptLayout(58, "minimal", true, "compact", 11, 1, 2, false, true, false, false, true);

        register.SetReceiptLayout(layout, register.Revision);

        Assert.AreEqual(58, register.ReceiptLayout?.PaperWidthMm);
        Assert.AreEqual("minimal", register.ReceiptLayout?.Design);
        Assert.AreEqual(false, register.ReceiptLayout?.ShowCustomer);
        Assert.AreEqual(1, register.Revision);
        Assert.Throws<DomainException>(() => new PosReceiptLayout(75, null, null, null, null, null, null, null, null, null, null, null));
        Assert.Throws<DomainException>(() => new PosReceiptLayout(null, "unknown", null, null, null, null, null, null, null, null, null, null));

        register.SetReceiptLayout(null, register.Revision);
        Assert.IsNull(register.ReceiptLayout);
        Assert.AreEqual(2, register.Revision);
    }

    [TestMethod]
    public void DocumentNumbering_UsesIndependentSequencesAndKeepsCountersWhenPrefixesChange()
    {
        var register = new PosRegister(Guid.NewGuid(), "NORTE", "Caja Norte", Guid.NewGuid());

        Assert.AreEqual("V-NORTE-000001", register.NextSaleNumber());
        Assert.AreEqual("V-NORTE-000002", register.NextSaleNumber());
        Assert.AreEqual("NC-NORTE-000001", register.NextReturnNumber());
        Assert.AreEqual("RC-NORTE-000001", register.NextCashReceiptNumber());
        Assert.AreEqual("G-NORTE-000001", register.NextCashExpenseNumber());

        register.ConfigureDocumentNumbering("FAC", "DEV", "REC", "GAS", 4, register.Revision);

        Assert.AreEqual("FAC0003", register.NextSaleNumber());
        Assert.AreEqual("DEV0002", register.NextReturnNumber());
        Assert.AreEqual("REC0002", register.NextCashReceiptNumber());
        Assert.AreEqual("GAS0002", register.NextCashExpenseNumber());
    }

    [TestMethod]
    public void DocumentNumbering_RejectsInvalidOrAmbiguousPrefixes()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        Assert.Throws<DomainException>(() => register.ConfigureDocumentNumbering("VENTAS!", "NC", "REC", "GAS", 6, register.Revision));
        Assert.Throws<DomainException>(() => register.ConfigureDocumentNumbering("V", "NC", "REC", "REC", 6, register.Revision));
        Assert.Throws<DomainException>(() => register.ConfigureDocumentNumbering("V", "NC", "REC", "GAS", 0, register.Revision));
        Assert.AreEqual(0, register.Revision);
    }
}
