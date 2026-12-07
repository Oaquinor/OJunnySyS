using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class TenantSubscriptionPaymentCardNetTests
{
    [TestMethod]
    public void Only_matching_provider_approval_confirms_and_repeated_confirmation_is_idempotent()
    {
        var (payment, sessionId, orderId, transactionId) = CreatePayment();
        var confirmedAt = DateTimeOffset.UtcNow;

        payment.ConfirmFromCardNet(sessionId, orderId, transactionId, "00", "00", "008123", "000000001234", confirmedAt);
        var revision = payment.Revision;
        payment.ConfirmFromCardNet(sessionId, orderId, transactionId, "00", "00", "008123", "000000001234", confirmedAt.AddMinutes(1));

        Assert.AreEqual(SubscriptionPaymentStatus.Confirmed, payment.Status);
        Assert.AreEqual(confirmedAt, payment.ReviewedAtUtc);
        Assert.AreEqual("008123", payment.CardNetAuthorizationCode);
        Assert.AreEqual("000000001234", payment.CardNetRetrievalReferenceNumber);
        Assert.IsNull(payment.CardNetSessionKeyProtected);
        Assert.IsTrue(payment.ReceiptNumber?.StartsWith("REC-", StringComparison.Ordinal));
        Assert.AreEqual(revision, payment.Revision);
    }

    [TestMethod]
    public void CardNet_rejects_mismatched_orders_and_non_approved_codes()
    {
        var (payment, sessionId, orderId, transactionId) = CreatePayment();

        Assert.ThrowsExactly<DomainException>(() => payment.ConfirmFromCardNet(sessionId, "OTHER", transactionId,
            "00", "00", "008123", "000000001234", DateTimeOffset.UtcNow));
        Assert.ThrowsExactly<DomainException>(() => payment.ConfirmFromCardNet(sessionId, orderId, transactionId,
            "05", "05", "", "", DateTimeOffset.UtcNow));
        Assert.AreEqual(SubscriptionPaymentStatus.AwaitingReview, payment.Status);
    }

    [TestMethod]
    public void Non_approved_result_marks_payment_rejected_without_receipt()
    {
        var (payment, sessionId, orderId, transactionId) = CreatePayment();

        payment.RejectFromCardNet(sessionId, orderId, transactionId, "05", "05", DateTimeOffset.UtcNow);

        Assert.AreEqual(SubscriptionPaymentStatus.Rejected, payment.Status);
        Assert.IsNull(payment.CardNetSessionKeyProtected);
        Assert.IsNull(payment.ReceiptNumber);
    }

    [TestMethod]
    public void Abandoned_cardnet_session_expires_and_erases_its_protected_key()
    {
        var (payment, _, _, _) = CreatePayment();

        Assert.IsFalse(payment.ExpireCardNetSession(payment.SubmittedAtUtc.AddMinutes(29)));
        Assert.IsTrue(payment.ExpireCardNetSession(payment.SubmittedAtUtc.AddMinutes(30)));

        Assert.AreEqual(SubscriptionPaymentStatus.Rejected, payment.Status);
        Assert.IsNull(payment.CardNetSessionKeyProtected);
        StringAssert.Contains(payment.ReviewNote!, "expiró");
    }

    private static (TenantSubscriptionPayment Payment, string SessionId, string OrderId, string TransactionId) CreatePayment()
    {
        var tenantId = Guid.NewGuid();
        var plan = new TenantPlan("starter", "Starter", 1250m, "DOP");
        var subscription = new TenantSubscription(tenantId, plan, SubscriptionInterval.Monthly, DateTimeOffset.UtcNow);
        var invoice = subscription.CreateInvoice(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(7));
        var payment = new TenantSubscriptionPayment(tenantId, invoice.Id, SubscriptionPaymentMethod.Cardnet,
            invoice.Amount, invoice.CurrencyCode, "CARDNET", DateTimeOffset.UtcNow);
        const string sessionId = "session-123";
        const string orderId = "OJ123456789012345678";
        const string transactionId = "123456";
        payment.AttachCardNetSession(sessionId, "protected-secret", orderId, transactionId);
        return (payment, sessionId, orderId, transactionId);
    }
}
