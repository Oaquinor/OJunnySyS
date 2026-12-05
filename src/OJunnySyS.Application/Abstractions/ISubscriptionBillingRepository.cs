using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Application.Abstractions;

public interface ISubscriptionBillingRepository
{
    Task<PlatformBillingPage> GetPlatformBillingAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TenantPlanSummary>> GetAvailablePlansAsync(CancellationToken cancellationToken = default);
    Task<TenantSubscriptionBillingSummary?> GetTenantBillingAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<TenantSubscriptionBillingSummary> StartAsync(Guid tenantId, Guid? actorUserId, string planCode, SubscriptionInterval interval, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<SubscriptionPaymentSummary> SubmitPaymentAsync(Guid tenantId, Guid? actorUserId, Guid invoiceId, SubscriptionPaymentMethod method,
        decimal amount, string currencyCode, string reference, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<SubscriptionPaymentSummary> ReviewPaymentAsync(Guid paymentId, Guid reviewerUserId, bool confirm,
        string? note, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task ProcessRenewalsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
}
