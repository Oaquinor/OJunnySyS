using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Application.Services;

public sealed class TenantSubscriptionBillingService(
    ISubscriptionBillingRepository repository,
    ITenantContext tenantContext)
{
    public Task<TenantSubscriptionBillingSummary?> GetMyBillingAsync(CancellationToken ct = default) =>
        repository.GetTenantBillingAsync(tenantContext.GetRequiredTenantId(), ct);

    public Task<IReadOnlyList<TenantPlanSummary>> GetAvailablePlansAsync(CancellationToken ct = default) =>
        repository.GetAvailablePlansAsync(ct);

    public Task<TenantSubscriptionBillingSummary> StartAsync(StartTenantSubscriptionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.PlanCode)) throw new DomainException("Selecciona un plan disponible.");
        return repository.StartAsync(tenantContext.GetRequiredTenantId(), tenantContext.CurrentUserId,
            request.PlanCode, request.Interval, DateTimeOffset.UtcNow, ct);
    }

    public Task<SubscriptionPaymentSummary> SubmitPaymentAsync(SubmitSubscriptionPaymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return repository.SubmitPaymentAsync(tenantContext.GetRequiredTenantId(), tenantContext.CurrentUserId, request.InvoiceId, request.Method,
            request.Amount, request.CurrencyCode, request.Reference, DateTimeOffset.UtcNow, ct);
    }

    public Task<PlatformBillingPage> GetPlatformBillingAsync(CancellationToken ct = default) =>
        repository.GetPlatformBillingAsync(ct);

    public Task<SubscriptionPaymentSummary> ReviewPaymentAsync(ReviewSubscriptionPaymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (tenantContext.CurrentUserId is not { } reviewerId || reviewerId == Guid.Empty)
            throw new DomainException("No se pudo identificar a la persona que concilia el pago.");
        return repository.ReviewPaymentAsync(request.PaymentId, reviewerId, request.Confirm, request.Note, DateTimeOffset.UtcNow, ct);
    }

    public Task ProcessRenewalsAsync(CancellationToken ct = default) =>
        repository.ProcessRenewalsAsync(DateTimeOffset.UtcNow, ct);
}
