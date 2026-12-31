using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface ISubscriptionBillingRepository
{
    Task<PlatformBillingPage> GetPlatformBillingAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TenantPlanSummary>> GetAvailablePlansAsync(CancellationToken cancellationToken = default);
    Task<TenantSubscriptionBillingSummary?> GetTenantBillingAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<TenantSubscriptionBillingSummary> StartAsync(Guid tenantId, Guid? actorUserId, string planCode, SubscriptionInterval interval, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<SubscriptionPaymentSummary> SubmitPaymentAsync(Guid tenantId, Guid? actorUserId, Guid invoiceId, SubscriptionPaymentMethod method,
        decimal amount, string currencyCode, string reference, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<CardNetInvoiceForCheckout?> GetCardNetInvoiceAsync(Guid tenantId, Guid invoiceId, CancellationToken cancellationToken = default);
    Task<SubscriptionPaymentSummary> RecordCardNetCheckoutAsync(Guid tenantId, Guid? actorUserId, Guid invoiceId,
        string sessionId, string protectedSessionKey, string orderId, string transactionId,
        DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<CardNetPendingCheckout?> GetCardNetCheckoutAsync(Guid tenantId, string sessionId,
        CancellationToken cancellationToken = default);
    Task<CardNetPendingCheckout?> GetCardNetCheckoutByPaymentAsync(Guid tenantId, Guid paymentId,
        CancellationToken cancellationToken = default);
    Task<SubscriptionPaymentSummary> ConfirmCardNetPaymentAsync(Guid tenantId, Guid? actorUserId, string sessionId,
        CardNetHostedTransactionResult result, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<SubscriptionPaymentSummary> RejectCardNetPaymentAsync(Guid tenantId, Guid? actorUserId, string sessionId,
        CardNetHostedTransactionResult result, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<SubscriptionPaymentSummary> ReviewPaymentAsync(Guid paymentId, Guid reviewerUserId, bool confirm,
        string? note, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task ProcessRenewalsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
}
