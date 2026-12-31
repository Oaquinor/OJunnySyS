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
    public void Only_the_lookup_expires_at_thirty_minutes_and_a_late_approval_can_still_settle()
    {
        var (payment, session, order, transaction) = CreatePayment();
        var deadline = payment.SubmittedAtUtc.AddMinutes(30);
        Assert.IsFalse(payment.ExpireCardNetSession(deadline.AddTicks(-1)));
        Assert.IsTrue(payment.ExpireCardNetSession(deadline));
        var version = payment.Revision;
        Assert.IsFalse(payment.ExpireCardNetSession(deadline.AddMinutes(1)));
        Assert.AreEqual(version, payment.Revision);
        Assert.AreEqual(SubscriptionPaymentStatus.AwaitingReview, payment.Status);
        Assert.IsNull(payment.CardNetSessionKeyProtected);
        Assert.IsNull(payment.ReviewedAtUtc);
        Assert.IsNull(payment.ReceiptNumber);
        Assert.AreEqual(session, payment.CardNetSessionId);
        Assert.AreEqual(order, payment.CardNetOrderId);
        Assert.AreEqual(transaction, payment.CardNetTransactionId);
        Assert.ThrowsExactly<DomainException>(() => payment.Confirm(Guid.NewGuid(), null, deadline));
        Assert.ThrowsExactly<DomainException>(() => payment.Reject(Guid.NewGuid(), "manual", deadline));
        payment.ConfirmFromCardNet(session, order, transaction, "00", "00", "000068", "000000000068", deadline.AddSeconds(2));
        Assert.AreEqual(SubscriptionPaymentStatus.Confirmed, payment.Status);
        Assert.IsNotNull(payment.ReceiptNumber);
    }

    [TestMethod]
    [DataRow("", "")]
    [DataRow("00", "05")]
    [DataRow("05", "00")]
    [DataRow("05", "")]
    [DataRow("09", "09")]
    [DataRow("10", "10")]
    [DataRow("68", "68")]
    [DataRow("91", "91")]
    [DataRow("94", "94")]
    [DataRow("96", "96")]
    [DataRow("XX", "XX")]
    public void An_uncertain_response_cannot_decline_the_payment(string code, string remote)
    {
        var (payment, session, order, transaction) = CreatePayment();
        Assert.ThrowsExactly<DomainException>(() => payment.RejectFromCardNet(session, order, transaction,
            code, remote, DateTimeOffset.UtcNow));
        Assert.AreEqual(SubscriptionPaymentStatus.AwaitingReview, payment.Status);
        Assert.IsNull(payment.ReceiptNumber);
        Assert.IsNull(payment.ReviewedAtUtc);
        Assert.IsNotNull(payment.CardNetSessionKeyProtected);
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
