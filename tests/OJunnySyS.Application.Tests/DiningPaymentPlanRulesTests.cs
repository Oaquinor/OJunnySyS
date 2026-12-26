using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class DiningPaymentPlanRulesTests
{
    [TestMethod]
    public void CashOnlyRequiresReceivedAmountAndKeepsChangeCalculationInput()
    {
        var plan = DiningPaymentPlanRules.Create(125m, 150m, null, 0m);

        Assert.AreEqual(125m, plan.CashAmount);
        Assert.AreEqual(150m, plan.CashReceived);
        Assert.AreEqual(PaymentMethod.Cash, plan.CheckoutMethod);
    }

    [TestMethod]
    public void NonCashCanCoverEntireBillWithoutCreatingZeroCashTender()
    {
        var plan = DiningPaymentPlanRules.Create(125m, 0m, PaymentMethodType.Card, 125m);

        Assert.AreEqual(0m, plan.CashAmount);
        Assert.AreEqual(0m, plan.CashReceived);
        Assert.AreEqual(PaymentMethod.Card, plan.CheckoutMethod);
    }

    [TestMethod]
    public void MixedPaymentKeepsBothTenderAmountAndUsesSplitSaleMethod()
    {
        var plan = DiningPaymentPlanRules.Create(125m, 50m, PaymentMethodType.Transfer, 75m);

        Assert.AreEqual(50m, plan.CashAmount);
        Assert.AreEqual(50m, plan.CashReceived);
        Assert.AreEqual(PaymentMethod.Other, plan.CheckoutMethod);
    }

    [TestMethod]
    public void RejectsInvalidNonCashAndCashRemainders()
    {
        Assert.ThrowsException<DomainException>(() => DiningPaymentPlanRules.Create(125m, 0m, PaymentMethodType.Card, 0m));
        Assert.ThrowsException<DomainException>(() => DiningPaymentPlanRules.Create(125m, 0m, PaymentMethodType.Card, 126m));
        Assert.ThrowsException<DomainException>(() => DiningPaymentPlanRules.Create(125m, 0m, PaymentMethodType.Card, 75m));
        Assert.ThrowsException<DomainException>(() => DiningPaymentPlanRules.Create(125m, 1m, PaymentMethodType.Transfer, 125m));
        Assert.ThrowsException<DomainException>(() => DiningPaymentPlanRules.Create(125m, 125m, PaymentMethodType.Cash, 50m));
        Assert.ThrowsException<DomainException>(() => DiningPaymentPlanRules.Create(125.001m, 125.01m, null, 0m));
        Assert.ThrowsException<DomainException>(() => DiningPaymentPlanRules.Create(125m, 125m, null, 1m));
    }
}
