using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfSubscriptionBillingRepository(IDbContextFactory<StoreDbContext> contextFactory)
    : ISubscriptionBillingRepository
{
    public async Task<PlatformBillingPage> GetPlatformBillingAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var plans = await db.TenantPlans.AsNoTracking().OrderBy(x => x.MonthlyPrice).ThenBy(x => x.Name).ToListAsync(cancellationToken);
        var subscriptions = await db.TenantSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc).Take(500).ToListAsync(cancellationToken);
        var tenants = await db.Tenants.AsNoTracking().ToDictionaryAsync(x => x.Id, cancellationToken);
        var invoices = await db.TenantSubscriptionInvoices.IgnoreQueryFilters().AsNoTracking()
            .Where(x => subscriptions.Select(s => s.Id).Contains(x.SubscriptionId))
            .OrderByDescending(x => x.IssuedAtUtc).ToListAsync(cancellationToken);
        var payments = await db.TenantSubscriptionPayments.IgnoreQueryFilters().AsNoTracking()
            .Where(x => invoices.Select(i => i.Id).Contains(x.InvoiceId))
            .OrderByDescending(x => x.SubmittedAtUtc).ToListAsync(cancellationToken);
        return new PlatformBillingPage(plans.Select(MapPlan).ToArray(), subscriptions.Select(subscription =>
            MapSubscription(subscription, tenants.GetValueOrDefault(subscription.TenantId), invoices, payments)).ToArray());
    }

    public async Task<IReadOnlyList<TenantPlanSummary>> GetAvailablePlansAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var plans = await db.TenantPlans.AsNoTracking().Where(x => x.IsAvailable)
            .OrderBy(x => x.MonthlyPrice).ThenBy(x => x.Name).ToListAsync(cancellationToken);
        return plans.Select(MapPlan).ToArray();
    }

    public async Task<TenantSubscriptionBillingSummary?> GetTenantBillingAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) throw new DomainException("No se encontró la empresa activa.");
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken);
        var subscription = await db.TenantSubscriptions.OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);
        if (tenant is null || subscription is null) return null;
        var invoices = await db.TenantSubscriptionInvoices.Where(x => x.SubscriptionId == subscription.Id)
            .OrderByDescending(x => x.IssuedAtUtc).ToListAsync(cancellationToken);
        var invoiceIds = invoices.Select(x => x.Id).ToArray();
        var payments = await db.TenantSubscriptionPayments.Where(x => invoiceIds.Contains(x.InvoiceId))
            .OrderByDescending(x => x.SubmittedAtUtc).ToListAsync(cancellationToken);
        return MapSubscription(subscription, tenant, invoices, payments);
    }

    public async Task<TenantSubscriptionBillingSummary> StartAsync(Guid tenantId, Guid? actorUserId, string planCode,
        SubscriptionInterval interval, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken)
            ?? throw new DomainException("No se encontró la empresa activa.");
        if (tenant.Status == TenantStatus.Closed) throw new DomainException("La empresa está cerrada y no puede contratar un plan.");
        var existing = await db.TenantSubscriptions.AnyAsync(x => x.Status != SubscriptionStatus.Canceled, cancellationToken);
        if (existing) throw new DomainException("Ya existe una suscripción vigente o pendiente. Revisa el plan y las facturas actuales antes de iniciar otra.");
        var normalizedCode = planCode.Trim().ToLowerInvariant();
        var plan = await db.TenantPlans.SingleOrDefaultAsync(x => x.Code == normalizedCode && x.IsAvailable, cancellationToken)
            ?? throw new DomainException("El plan no está disponible.");
        var subscription = new TenantSubscription(tenantId, plan, interval, nowUtc);
        var invoice = subscription.CreateInvoice(nowUtc, nowUtc.AddDays(7));
        db.TenantSubscriptions.Add(subscription);
        db.TenantSubscriptionInvoices.Add(invoice);
        db.CurrentUserId = actorUserId;
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, actorUserId, null, AuditAction.Created,
            "Suscripciones", "Plan y facturas", "SubscriptionInvoice", invoice.Id, nowUtc,
            "Issued", null, "SubscriptionInvoiceIssued", null, "[\"PlanCode\",\"Amount\",\"CurrencyCode\"]",
            System.Text.Json.JsonSerializer.Serialize(new { planCode = invoice.PlanCode, invoice.Amount, invoice.CurrencyCode })));
        await db.SaveChangesAsync(cancellationToken);
        return (await GetTenantBillingAsync(tenantId, cancellationToken))!;
    }

    private static async Task<TenantSubscriptionInvoice> LockInvoiceAsync(StoreDbContext db, Guid tenantId,
        Guid invoiceId, CancellationToken cancellationToken) =>
        await db.TenantSubscriptionInvoices
            .FromSqlInterpolated($"SELECT * FROM TenantSubscriptionInvoices WHERE Id = {invoiceId} AND TenantId = {tenantId} FOR UPDATE")
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("No se encontró la factura de suscripción.");

    // Old builds saved a timeout as a decline. Keep its audit history, but never use it as proof of nonpayment.
    private const string LegacyExpiry = "La sesión CardNET expiró sin confirmación. Inicia un nuevo intento desde la factura.";

    private static async Task EnsureNoUnresolvedCardAsync(StoreDbContext db, Guid tenantId, Guid invoiceId,
        CancellationToken cancellationToken)
    {
        if (await db.TenantSubscriptionPayments.AnyAsync(x => x.TenantId == tenantId && x.InvoiceId == invoiceId
            && x.Method == SubscriptionPaymentMethod.Cardnet
            && (x.Status == SubscriptionPaymentStatus.AwaitingReview
                || (x.Status == SubscriptionPaymentStatus.Rejected && x.ReviewNote == LegacyExpiry)), cancellationToken))
            throw new DomainException(TenantSubscriptionPayment.CardNetPendingMessage);
    }

    public async Task<SubscriptionPaymentSummary> SubmitPaymentAsync(Guid tenantId, Guid? actorUserId, Guid invoiceId,
        SubscriptionPaymentMethod method, decimal amount, string currencyCode, string reference,
        DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        if (method != SubscriptionPaymentMethod.BankTransfer)
            throw new DomainException("El pago online con tarjeta aún no está habilitado para esta cuenta.");
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var invoice = await LockInvoiceAsync(db, tenantId, invoiceId, cancellationToken);
        await EnsureNoUnresolvedCardAsync(db, tenantId, invoiceId, cancellationToken);
        if (invoice.Status != SubscriptionInvoiceStatus.Open) throw new DomainException("Solo puedes reportar pagos de facturas abiertas.");
        if (amount != invoice.Amount || !string.Equals(currencyCode, invoice.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            throw new DomainException("El importe y la moneda deben coincidir exactamente con la factura.");
        if (await db.TenantSubscriptionPayments.AnyAsync(x => x.InvoiceId == invoiceId && x.Status == SubscriptionPaymentStatus.Confirmed, cancellationToken))
            throw new DomainException("Esta factura ya tiene un pago confirmado.");
        var payment = new TenantSubscriptionPayment(tenantId, invoiceId, method, amount,
            currencyCode.ToUpperInvariant(), reference, nowUtc);
        db.TenantSubscriptionPayments.Add(payment);
        db.CurrentUserId = actorUserId;
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, actorUserId, null, AuditAction.Created,
            "Suscripciones", "Plan y facturas", "SubscriptionPayment", payment.Id, nowUtc,
            "Reported", null, "SubscriptionPaymentReported", null, "[\"InvoiceId\",\"Amount\",\"CurrencyCode\"]",
            System.Text.Json.JsonSerializer.Serialize(new { payment.InvoiceId, payment.Amount, payment.CurrencyCode })));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == tenantId, cancellationToken);
        return MapPayment(payment, tenant.Name, invoice.Number);
    }

    public async Task<CardNetInvoiceForCheckout?> GetCardNetInvoiceAsync(Guid tenantId, Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || invoiceId == Guid.Empty) return null;
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        var invoice = await db.TenantSubscriptionInvoices.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == invoiceId, cancellationToken);
        if (invoice?.Status == SubscriptionInvoiceStatus.Open)
            await EnsureNoUnresolvedCardAsync(db, tenantId, invoiceId, cancellationToken);
        return invoice is null ? null : new CardNetInvoiceForCheckout(invoice.Id, invoice.Number,
            invoice.Amount, invoice.CurrencyCode, invoice.Status);
    }

    public async Task<SubscriptionPaymentSummary> RecordCardNetCheckoutAsync(Guid tenantId, Guid? actorUserId,
        Guid invoiceId, string sessionId, string protectedSessionKey, string orderId, string transactionId,
        DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var invoice = await LockInvoiceAsync(db, tenantId, invoiceId, cancellationToken);
        if (invoice.Status != SubscriptionInvoiceStatus.Open)
            throw new DomainException("Solo puedes pagar facturas de suscripción abiertas.");
        await EnsureNoUnresolvedCardAsync(db, tenantId, invoiceId, cancellationToken);
        if (await db.TenantSubscriptionPayments.AnyAsync(x => x.InvoiceId == invoiceId
            && x.Status == SubscriptionPaymentStatus.Confirmed, cancellationToken))
            throw new DomainException("Esta factura ya tiene un pago confirmado.");

        var payment = new TenantSubscriptionPayment(tenantId, invoice.Id, SubscriptionPaymentMethod.Cardnet,
            invoice.Amount, invoice.CurrencyCode, "CARDNET", nowUtc);
        payment.AttachCardNetSession(sessionId, protectedSessionKey, orderId, transactionId);
        db.TenantSubscriptionPayments.Add(payment);
        db.CurrentUserId = actorUserId;
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, actorUserId, null, AuditAction.Created,
            "Suscripciones", "Plan y facturas", "SubscriptionPayment", payment.Id, nowUtc,
            "CardNetCheckoutStarted", null, "CardNetCheckoutStarted", null,
            "[\"InvoiceId\",\"Amount\",\"CurrencyCode\"]",
            System.Text.Json.JsonSerializer.Serialize(new { payment.InvoiceId, payment.Amount, payment.CurrencyCode })));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == tenantId, cancellationToken);
        return MapPayment(payment, tenant.Name, invoice.Number);
    }

    public Task<CardNetPendingCheckout?> GetCardNetCheckoutAsync(Guid tenantId, string sessionId,
        CancellationToken cancellationToken = default) =>
        FindCardNetCheckoutAsync(tenantId, null, sessionId, cancellationToken);

    public Task<CardNetPendingCheckout?> GetCardNetCheckoutByPaymentAsync(Guid tenantId, Guid paymentId,
        CancellationToken cancellationToken = default) =>
        FindCardNetCheckoutAsync(tenantId, paymentId, null, cancellationToken);

    private async Task<CardNetPendingCheckout?> FindCardNetCheckoutAsync(Guid tenantId, Guid? paymentId,
        string? sessionId, CancellationToken cancellationToken)
    {
        if (tenantId == Guid.Empty || paymentId == Guid.Empty ||
            (paymentId is null && (string.IsNullOrWhiteSpace(sessionId) || sessionId.Length > 80))) return null;
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        var payments = db.TenantSubscriptionPayments.Where(x =>
            x.TenantId == tenantId && x.Method == SubscriptionPaymentMethod.Cardnet);
        var payment = paymentId is { } id
            ? await payments.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            : await payments.SingleOrDefaultAsync(x => x.CardNetSessionId == sessionId, cancellationToken);
        if (payment is null || payment.CardNetOrderId is null || payment.CardNetTransactionId is null ||
            string.IsNullOrWhiteSpace(payment.CardNetSessionId)) return null;
        // MySQL puede ignorar mayúsculas y espacios finales. SESSION es un identificador opaco.
        if (sessionId is not null && !string.Equals(payment.CardNetSessionId, sessionId, StringComparison.Ordinal))
            return null;
        if (payment.ExpireCardNetSession(DateTimeOffset.UtcNow))
        {
            db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, null, null, AuditAction.Updated,
                "Suscripciones", "Plan y facturas", "SubscriptionPayment", payment.Id, DateTimeOffset.UtcNow,
                "LookupExpired", null, "CardNetLookupExpired", null, "[\"CardNetSessionKeyProtected\"]",
                System.Text.Json.JsonSerializer.Serialize(new { method = "Cardnet", status = payment.Status.ToString() })));
            await db.SaveChangesAsync(cancellationToken);
        }
        var invoice = await db.TenantSubscriptionInvoices.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == payment.InvoiceId, cancellationToken);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken);
        if (invoice is null || tenant is null) return null;
        var summary = MapPayment(payment, tenant.Name, invoice.Number);
        return new CardNetPendingCheckout(payment.Id, payment.InvoiceId, payment.CardNetSessionId,
            payment.CardNetSessionKeyProtected, payment.CardNetOrderId, payment.CardNetTransactionId,
            payment.Amount, payment.CurrencyCode, summary.Status, payment.SubmittedAtUtc, summary);
    }

    public async Task<SubscriptionPaymentSummary> ConfirmCardNetPaymentAsync(Guid tenantId, Guid? actorUserId, string sessionId,
        CardNetHostedTransactionResult result, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        var payment = await db.TenantSubscriptionPayments.SingleOrDefaultAsync(x =>
            x.Method == SubscriptionPaymentMethod.Cardnet && x.CardNetSessionId == sessionId, cancellationToken)
            ?? throw new DomainException("No se encontró el pago CardNET de esta empresa.");
        var invoice = await db.TenantSubscriptionInvoices.SingleOrDefaultAsync(x => x.Id == payment.InvoiceId, cancellationToken)
            ?? throw new DomainException("No se encontró la factura de este pago.");
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken)
            ?? throw new DomainException("No se encontró la empresa asociada al pago.");
        db.CurrentUserId = actorUserId;
        if (payment.Status == SubscriptionPaymentStatus.Confirmed)
            return MapPayment(payment, tenant.Name, invoice.Number);
        if (invoice.Status != SubscriptionInvoiceStatus.Open)
            throw new DomainException("La factura ya no está abierta.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var subscription = await db.TenantSubscriptions.SingleOrDefaultAsync(x => x.Id == invoice.SubscriptionId, cancellationToken)
            ?? throw new DomainException("No se encontró la suscripción asociada a la factura.");
        if (await db.TenantSubscriptionPayments.AnyAsync(x => x.InvoiceId == invoice.Id && x.Id != payment.Id
            && x.Status == SubscriptionPaymentStatus.Confirmed, cancellationToken))
            throw new DomainException("Otra conciliación ya confirmó el pago de esta factura.");
        await EnsurePlanLimitsAsync(db, tenant, subscription.PlanCode, cancellationToken);
        payment.ConfirmFromCardNet(sessionId, result.OrderId ?? string.Empty, result.TransactionId ?? string.Empty,
            result.ResponseCode ?? string.Empty, result.RemoteResponseCode ?? string.Empty,
            result.AuthorizationCode ?? string.Empty, result.RetrievalReferenceNumber ?? string.Empty, nowUtc);
        invoice.MarkPaid(nowUtc);
        subscription.ConfirmPayment(invoice, nowUtc);
        tenant.ActivateFromSubscription(subscription.PlanCode, invoice.PeriodEndUtc);
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, actorUserId, null, AuditAction.Updated,
            "Suscripciones", "Plan y facturas", "SubscriptionPayment", payment.Id, nowUtc,
            "Confirmed", null, "CardNetSubscriptionPaymentConfirmed", null,
            "[\"Status\",\"ReviewedAtUtc\"]",
            System.Text.Json.JsonSerializer.Serialize(new { method = "Cardnet", status = payment.Status.ToString() })));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MapPayment(payment, tenant.Name, invoice.Number);
    }

    public async Task<SubscriptionPaymentSummary> RejectCardNetPaymentAsync(Guid tenantId, Guid? actorUserId, string sessionId,
        CardNetHostedTransactionResult result, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        var payment = await db.TenantSubscriptionPayments.SingleOrDefaultAsync(x =>
            x.Method == SubscriptionPaymentMethod.Cardnet && x.CardNetSessionId == sessionId, cancellationToken)
            ?? throw new DomainException("No se encontró el pago CardNET de esta empresa.");
        db.CurrentUserId = actorUserId;
        var invoice = await db.TenantSubscriptionInvoices.SingleOrDefaultAsync(x => x.Id == payment.InvoiceId, cancellationToken)
            ?? throw new DomainException("No se encontró la factura de este pago.");
        if (payment.Status == SubscriptionPaymentStatus.Confirmed)
            throw new DomainException("El pago ya fue confirmado y no se puede rechazar.");
        if (!string.IsNullOrWhiteSpace(result.AuthorizationCode))
            throw new DomainException(TenantSubscriptionPayment.CardNetPendingMessage);
        payment.RejectFromCardNet(sessionId, result.OrderId ?? string.Empty, result.TransactionId ?? string.Empty,
            result.ResponseCode ?? string.Empty, result.RemoteResponseCode ?? string.Empty, nowUtc);
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, actorUserId, null, AuditAction.Updated,
            "Suscripciones", "Plan y facturas", "SubscriptionPayment", payment.Id, nowUtc,
            "Rejected", null, "CardNetSubscriptionPaymentRejected", null,
            "[\"Status\",\"ReviewedAtUtc\"]",
            System.Text.Json.JsonSerializer.Serialize(new { method = "Cardnet", status = payment.Status.ToString() })));
        await db.SaveChangesAsync(cancellationToken);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == tenantId, cancellationToken);
        return MapPayment(payment, tenant.Name, invoice.Number);
    }

    public async Task<SubscriptionPaymentSummary> ReviewPaymentAsync(Guid paymentId, Guid reviewerUserId,
        bool confirm, string? note, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var payment = await db.TenantSubscriptionPayments.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == paymentId, cancellationToken)
            ?? throw new DomainException("No se encontró el pago que intentas conciliar.");
        var invoice = await db.TenantSubscriptionInvoices.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == payment.TenantId && x.Id == payment.InvoiceId, cancellationToken)
            ?? throw new DomainException("No se encontró la factura de este pago.");
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == payment.TenantId, cancellationToken)
            ?? throw new DomainException("No se encontró la empresa asociada al pago.");
        if (payment.Method == SubscriptionPaymentMethod.Cardnet)
            throw new DomainException("Los pagos CardNET solo se confirman al verificar la respuesta del proveedor.");
        db.CurrentTenantId = payment.TenantId;
        db.CurrentUserId = reviewerUserId;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var subscription = await db.TenantSubscriptions.SingleOrDefaultAsync(x => x.Id == invoice.SubscriptionId, cancellationToken)
            ?? throw new DomainException("No se encontró la suscripción asociada a la factura.");
        if (confirm)
        {
            await EnsureNoUnresolvedCardAsync(db, payment.TenantId, invoice.Id, cancellationToken);
            if (invoice.Status != SubscriptionInvoiceStatus.Open) throw new DomainException("La factura ya no está abierta.");
            if (await db.TenantSubscriptionPayments.AnyAsync(x => x.InvoiceId == invoice.Id && x.Id != payment.Id && x.Status == SubscriptionPaymentStatus.Confirmed, cancellationToken))
                throw new DomainException("Otra conciliación ya confirmó el pago de esta factura.");
            var plan = await db.TenantPlans.SingleOrDefaultAsync(x => x.Code == subscription.PlanCode, cancellationToken)
                ?? throw new DomainException("No se encontró el plan asociado a la suscripción.");
            var activeUserCount = await db.Users.CountAsync(x => x.TenantId == tenant.Id && x.EmailConfirmed &&
                (x.LockoutEnd == null || x.LockoutEnd <= nowUtc), cancellationToken);
            var productCount = await db.Products.IgnoreQueryFilters().CountAsync(x => x.TenantId == tenant.Id, cancellationToken);
            if (plan.MaxUsers is { } maxUsers && activeUserCount > maxUsers)
                throw new DomainException($"La empresa tiene {activeUserCount} cuentas activas y el plan admite {maxUsers}. Reduce los accesos antes de activar.");
            if (plan.MaxProducts is { } maxProducts && productCount > maxProducts)
                throw new DomainException($"La empresa tiene {productCount} productos y el plan admite {maxProducts}. Reduce el catálogo antes de activar.");
            payment.Confirm(reviewerUserId, note, nowUtc);
            invoice.MarkPaid(nowUtc);
            subscription.ConfirmPayment(invoice, nowUtc);
            tenant.ActivateFromSubscription(subscription.PlanCode, invoice.PeriodEndUtc);
        }
        else
        {
            payment.Reject(reviewerUserId, note ?? string.Empty, nowUtc);
        }
        db.TenantAuditEvents.Add(new TenantAuditEvent(payment.TenantId, reviewerUserId, null,
            AuditAction.Updated, "Suscripciones", "Plan y facturas", "SubscriptionPayment", payment.Id,
            nowUtc, confirm ? "Confirmed" : "Rejected", null,
            confirm ? "SubscriptionPaymentConfirmed" : "SubscriptionPaymentRejected", null,
            "[\"Status\",\"ReviewedAtUtc\"]",
            System.Text.Json.JsonSerializer.Serialize(new { previousStatus = SubscriptionPaymentStatus.AwaitingReview.ToString(), status = payment.Status.ToString() })));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MapPayment(payment, tenant.Name, invoice.Number);
    }

    public async Task ProcessRenewalsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var subscriptions = await db.TenantSubscriptions.IgnoreQueryFilters()
            .Where(x => x.Status == SubscriptionStatus.Active || x.Status == SubscriptionStatus.PastDue)
            .ToListAsync(cancellationToken);
        if (subscriptions.Count == 0) return;

        var subscriptionIds = subscriptions.Select(x => x.Id).ToArray();
        var invoices = await db.TenantSubscriptionInvoices.IgnoreQueryFilters()
            .Where(x => subscriptionIds.Contains(x.SubscriptionId))
            .ToListAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var issuedThrough = nowUtc.AddDays(7);
        foreach (var subscription in subscriptions)
        {
            if (nowUtc >= subscription.CurrentPeriodEndUtc) subscription.MarkPastDue();
            var related = invoices.Where(x => x.SubscriptionId == subscription.Id).ToArray();
            foreach (var staleInvoice in related.Where(x => x.Status == SubscriptionInvoiceStatus.Open && x.PeriodEndUtc <= nowUtc))
                staleInvoice.Void();

            var hasUpcomingInvoice = related.Any(x => x.Status == SubscriptionInvoiceStatus.Open &&
                x.PeriodStartUtc >= subscription.CurrentPeriodEndUtc && x.PeriodEndUtc > nowUtc);
            if (subscription.CurrentPeriodEndUtc > issuedThrough || hasUpcomingInvoice) continue;

            var invoice = subscription.CreateNextInvoice(nowUtc);
            db.TenantSubscriptionInvoices.Add(invoice);
            db.TenantAuditEvents.Add(new TenantAuditEvent(invoice.TenantId, null, null, AuditAction.Created,
                "Suscripciones", "Renovación automática", "SubscriptionInvoice", invoice.Id, nowUtc,
                "Issued", null, "SubscriptionRenewalInvoiceIssued", null, "[\"PlanCode\",\"Amount\",\"CurrencyCode\"]",
                System.Text.Json.JsonSerializer.Serialize(new { planCode = invoice.PlanCode, invoice.Amount, invoice.CurrencyCode })));
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static TenantPlanSummary MapPlan(TenantPlan plan) => new(plan.Id, plan.Code, plan.Name,
        plan.MonthlyPrice, plan.CurrencyCode, plan.IsAvailable, plan.MaxUsers, plan.MaxProducts);

    private static TenantSubscriptionBillingSummary MapSubscription(TenantSubscription subscription, Tenant? tenant,
        IReadOnlyCollection<TenantSubscriptionInvoice> invoices, IReadOnlyCollection<TenantSubscriptionPayment> payments)
    {
        var invoiceMap = invoices.ToDictionary(x => x.Id);
        return new TenantSubscriptionBillingSummary(subscription.Id, subscription.TenantId, tenant?.Name ?? "Empresa cerrada",
            tenant?.OwnerEmail ?? string.Empty, subscription.PlanCode, subscription.PlanName, subscription.Interval,
            subscription.Price, subscription.CurrencyCode, subscription.Status, subscription.CurrentPeriodStartUtc,
            subscription.CurrentPeriodEndUtc,
            invoices.Where(x => x.SubscriptionId == subscription.Id).Select(x => new SubscriptionInvoiceSummary(x.Id,
                x.TenantId, tenant?.Name ?? "Empresa cerrada", x.SubscriptionId, x.Number, x.PlanName, x.Amount,
                x.CurrencyCode, x.PeriodStartUtc, x.PeriodEndUtc, x.IssuedAtUtc, x.DueAtUtc, x.Status, x.PaidAtUtc)).ToArray(),
            payments.Where(x => invoiceMap.ContainsKey(x.InvoiceId)).Select(x => MapPayment(x,
                tenant?.Name ?? "Empresa cerrada", invoiceMap[x.InvoiceId].Number)).ToArray());
    }

    private static SubscriptionPaymentSummary MapPayment(TenantSubscriptionPayment payment, string tenantName, string invoiceNumber)
    {
        var legacy = payment.Method == SubscriptionPaymentMethod.Cardnet
            && payment.Status == SubscriptionPaymentStatus.Rejected && payment.ReviewNote == LegacyExpiry;
        return new(payment.Id, payment.TenantId, tenantName, invoiceNumber, payment.Method, payment.Amount, payment.CurrencyCode,
            payment.Reference, legacy ? SubscriptionPaymentStatus.AwaitingReview : payment.Status, payment.SubmittedAtUtc,
            legacy ? null : payment.ReviewedAtUtc, legacy ? null : payment.ReviewNote, payment.ReceiptNumber);
    }

    private static async Task EnsurePlanLimitsAsync(StoreDbContext db, Tenant tenant, string planCode,
        CancellationToken cancellationToken)
    {
        var plan = await db.TenantPlans.SingleOrDefaultAsync(x => x.Code == planCode, cancellationToken)
            ?? throw new DomainException("No se encontró el plan asociado a la suscripción.");
        var activeUserCount = await db.Users.CountAsync(x => x.TenantId == tenant.Id && x.EmailConfirmed
            && (x.LockoutEnd == null || x.LockoutEnd <= DateTimeOffset.UtcNow), cancellationToken);
        var productCount = await db.Products.IgnoreQueryFilters().CountAsync(x => x.TenantId == tenant.Id, cancellationToken);
        if (plan.MaxUsers is { } maxUsers && activeUserCount > maxUsers)
            throw new DomainException($"La empresa tiene {activeUserCount} cuentas activas y el plan admite {maxUsers}. Reduce los accesos antes de activar.");
        if (plan.MaxProducts is { } maxProducts && productCount > maxProducts)
            throw new DomainException($"La empresa tiene {productCount} productos y el plan admite {maxProducts}. Reduce el catálogo antes de activar.");
    }
}
