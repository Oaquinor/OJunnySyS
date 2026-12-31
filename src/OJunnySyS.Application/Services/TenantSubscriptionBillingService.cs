using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Application.Services;

public sealed class TenantSubscriptionBillingService(
    ISubscriptionBillingRepository repository,
    ITenantContext tenantContext,
    ICardNetHostedCheckoutGateway cardNetGateway,
    ISecretProtector secretProtector)
{
    public bool IsCardNetCheckoutEnabled => cardNetGateway.IsEnabled;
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

    public async Task<CardNetCheckoutLaunch> StartCardNetCheckoutAsync(StartCardNetCheckoutRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!cardNetGateway.IsEnabled) throw new DomainException("El pago con tarjeta aún no está habilitado.");
        var tenantId = tenantContext.GetRequiredTenantId();
        var invoice = await repository.GetCardNetInvoiceAsync(tenantId, request.InvoiceId, ct)
            ?? throw new DomainException("No se encontró la factura de suscripción.");
        if (invoice.Status != SubscriptionInvoiceStatus.Open)
            throw new DomainException("Solo puedes pagar facturas abiertas.");
        if (invoice.Amount <= 0m || decimal.Round(invoice.Amount * 100m, 0) != invoice.Amount * 100m)
            throw new DomainException("El importe de la factura no se puede procesar con CardNET.");

        var amountMinorUnits = decimal.ToInt64(invoice.Amount * 100m);
        var orderId = "OJ" + request.InvoiceId.ToString("N")[..18].ToUpperInvariant();
        var transactionId = System.Security.Cryptography.RandomNumberGenerator.GetInt32(0, 1_000_000)
            .ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        var session = await cardNetGateway.CreateSessionAsync(new CardNetHostedSessionRequest(amountMinorUnits, 0,
            invoice.CurrencyCode, orderId, transactionId, request.ReturnUrl, request.CancelUrl), ct);
        var protectedSessionKey = secretProtector.Protect(tenantId, session.SessionKey);
        await repository.RecordCardNetCheckoutAsync(tenantId, tenantContext.CurrentUserId, invoice.InvoiceId,
            session.SessionId, protectedSessionKey, orderId, transactionId, DateTimeOffset.UtcNow, ct);
        return new CardNetCheckoutLaunch(cardNetGateway.GetAuthorizationUri(), session.SessionId,
            invoice.InvoiceNumber, invoice.Amount, invoice.CurrencyCode);
    }

    public async Task<SubscriptionPaymentSummary> VerifyCardNetCheckoutAsync(string sessionId,
        CancellationToken ct = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var checkout = await repository.GetCardNetCheckoutAsync(tenantId, sessionId, ct);
        return await VerifyCheckoutAsync(tenantId, checkout, ct);
    }

    public async Task<SubscriptionPaymentSummary> VerifyCardNetPaymentAsync(Guid paymentId,
        CancellationToken ct = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        if (paymentId == Guid.Empty) throw new DomainException("Selecciona un pago CardNET válido.");
        var checkout = await repository.GetCardNetCheckoutByPaymentAsync(tenantId, paymentId, ct);
        return await VerifyCheckoutAsync(tenantId, checkout, ct);
    }

    private async Task<SubscriptionPaymentSummary> VerifyCheckoutAsync(Guid tenantId,
        CardNetPendingCheckout? checkout, CancellationToken ct)
    {
        if (checkout is null || checkout.PaymentSummary.TenantId != tenantId)
            throw new DomainException("No se encontró una sesión CardNET pendiente de esta empresa.");
        if (checkout.Status == SubscriptionPaymentStatus.Confirmed)
            return checkout.PaymentSummary;
        if (checkout.Status == SubscriptionPaymentStatus.Rejected)
            return checkout.PaymentSummary;
        if (TenantSubscriptionPayment.CardNetLookupExpired(checkout.StartedAtUtc, DateTimeOffset.UtcNow)
            || string.IsNullOrWhiteSpace(checkout.ProtectedSessionKey))
            throw new DomainException(TenantSubscriptionPayment.CardNetPendingMessage);

        CardNetHostedTransactionResult result;
        try
        {
            var sessionKey = secretProtector.Unprotect(tenantId, checkout.ProtectedSessionKey);
            result = await cardNetGateway.GetTransactionResultAsync(checkout.SessionId, sessionKey, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is
            InvalidOperationException or HttpRequestException or OperationCanceledException or TimeoutException
            or System.Text.Json.JsonException or System.Security.Cryptography.CryptographicException or ArgumentException)
        {
            // A missing lookup (including 404) says nothing about settlement. Never log the lookup URL.
            throw new DomainException(TenantSubscriptionPayment.CardNetPendingMessage);
        }
        if (!string.Equals(result.OrderId, checkout.OrderId, StringComparison.Ordinal)
            || !string.Equals(result.TransactionId, checkout.TransactionId, StringComparison.Ordinal))
            throw new DomainException(TenantSubscriptionPayment.CardNetPendingMessage);
        if (result.ResponseCode == "00" && result.RemoteResponseCode == "00"
            && !string.IsNullOrWhiteSpace(result.AuthorizationCode)
            && !string.IsNullOrWhiteSpace(result.RetrievalReferenceNumber))
            return await repository.ConfirmCardNetPaymentAsync(tenantId, tenantContext.CurrentUserId,
                checkout.SessionId, result, DateTimeOffset.UtcNow, ct);

        if (TenantSubscriptionPayment.IsCardNetDecline(result.ResponseCode, result.RemoteResponseCode)
            && string.IsNullOrWhiteSpace(result.AuthorizationCode))
            return await repository.RejectCardNetPaymentAsync(tenantId, tenantContext.CurrentUserId,
                checkout.SessionId, result, DateTimeOffset.UtcNow, ct);

        throw new DomainException(TenantSubscriptionPayment.CardNetPendingMessage);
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
