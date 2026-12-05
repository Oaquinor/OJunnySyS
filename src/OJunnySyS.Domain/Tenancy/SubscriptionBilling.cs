using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tenancy;

public enum SubscriptionInterval { Monthly, Annual }
public enum SubscriptionStatus { PendingPayment, Active, PastDue, Canceled }
public enum SubscriptionInvoiceStatus { Open, Paid, Void }
public enum SubscriptionPaymentStatus { AwaitingReview, Confirmed, Rejected }
public enum SubscriptionPaymentMethod { BankTransfer, Cardnet }

/// <summary>A tenant's paid SaaS agreement. Price and plan name are snapshots, so later catalog edits do not rewrite the contract.</summary>
public sealed class TenantSubscription : TenantEntity
{
    private TenantSubscription() { }

    public TenantSubscription(Guid tenantId, TenantPlan plan, SubscriptionInterval interval, DateTimeOffset startedAtUtc)
        : base(tenantId)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.IsAvailable) throw new DomainException("El plan ya no está disponible para nuevas suscripciones.");
        if (interval is not (SubscriptionInterval.Monthly or SubscriptionInterval.Annual)) throw new DomainException("El ciclo de suscripción no es válido.");

        PlanCode = plan.Code;
        PlanName = plan.Name;
        Interval = interval;
        Price = decimal.Round(plan.MonthlyPrice * (interval == SubscriptionInterval.Annual ? 12 : 1), 2, MidpointRounding.AwayFromZero);
        CurrencyCode = plan.CurrencyCode;
        Status = SubscriptionStatus.PendingPayment;
        CurrentPeriodStartUtc = startedAtUtc.ToUniversalTime();
        CurrentPeriodEndUtc = NextPeriod(CurrentPeriodStartUtc, interval);
        MarkUpdated();
    }

    public string PlanCode { get; private set; } = string.Empty;
    public string PlanName { get; private set; } = string.Empty;
    public SubscriptionInterval Interval { get; private set; }
    public decimal Price { get; private set; }
    public string CurrencyCode { get; private set; } = "DOP";
    public SubscriptionStatus Status { get; private set; }
    public DateTimeOffset CurrentPeriodStartUtc { get; private set; }
    public DateTimeOffset CurrentPeriodEndUtc { get; private set; }
    public DateTimeOffset? CanceledAtUtc { get; private set; }
    public long Revision { get; private set; }

    public TenantSubscriptionInvoice CreateInvoice(DateTimeOffset issuedAtUtc, DateTimeOffset dueAtUtc)
    {
        if (Status == SubscriptionStatus.Canceled) throw new DomainException("No se pueden emitir cargos para una suscripción cancelada.");
        if (dueAtUtc < issuedAtUtc) throw new DomainException("El vencimiento no puede ser anterior a la emisión.");
        return new TenantSubscriptionInvoice(TenantId, Id, PlanCode, PlanName, Interval, Price, CurrencyCode,
            CurrentPeriodStartUtc, CurrentPeriodEndUtc, issuedAtUtc, dueAtUtc);
    }

    public TenantSubscriptionInvoice CreateNextInvoice(DateTimeOffset issuedAtUtc)
    {
        if (Status is SubscriptionStatus.Canceled or SubscriptionStatus.PendingPayment)
            throw new DomainException("Solo una suscripción activa puede emitir una renovación.");
        var issuedAt = issuedAtUtc.ToUniversalTime();
        var nextStart = CurrentPeriodEndUtc > issuedAt ? CurrentPeriodEndUtc : issuedAt;
        var nextEnd = nextStart.AddMonths(Interval == SubscriptionInterval.Annual ? 12 : 1);
        return new TenantSubscriptionInvoice(TenantId, Id, PlanCode, PlanName, Interval, Price, CurrencyCode,
            nextStart, nextEnd, issuedAtUtc, nextStart.AddDays(7));
    }

    public void ConfirmPayment(TenantSubscriptionInvoice invoice, DateTimeOffset paidAtUtc)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        if (Status == SubscriptionStatus.Canceled) throw new DomainException("La suscripción está cancelada.");
        if (invoice.SubscriptionId != Id || invoice.TenantId != TenantId)
            throw new DomainException("La factura no pertenece a esta suscripción.");
        Status = SubscriptionStatus.Active;
        if (invoice.PeriodEndUtc > CurrentPeriodEndUtc)
        {
            if (invoice.PeriodStartUtc < CurrentPeriodEndUtc) throw new DomainException("El período de renovación se solapa con un período ya contratado.");
            CurrentPeriodStartUtc = invoice.PeriodStartUtc;
            CurrentPeriodEndUtc = invoice.PeriodEndUtc;
        }
        Revision++;
        MarkUpdated();
    }

    public void MarkPastDue()
    {
        if (Status is SubscriptionStatus.Canceled or SubscriptionStatus.PastDue) return;
        Status = SubscriptionStatus.PastDue;
        Revision++;
        MarkUpdated();
    }

    public void Cancel(DateTimeOffset canceledAtUtc)
    {
        if (Status == SubscriptionStatus.Canceled) return;
        Status = SubscriptionStatus.Canceled;
        CanceledAtUtc = canceledAtUtc.ToUniversalTime();
        Revision++;
        MarkUpdated();
    }

    private static DateTimeOffset NextPeriod(DateTimeOffset startUtc, SubscriptionInterval interval) =>
        interval == SubscriptionInterval.Annual ? startUtc.AddYears(1) : startUtc.AddMonths(1);

}

/// <summary>Non-fiscal SaaS charge document. A DGII/e-CF document is only emitted when applicable under OJunnySyS's fiscal registration.</summary>
public sealed class TenantSubscriptionInvoice : TenantEntity
{
    private TenantSubscriptionInvoice() { }

    internal TenantSubscriptionInvoice(Guid tenantId, Guid subscriptionId, string planCode, string planName,
        SubscriptionInterval interval, decimal amount, string currencyCode, DateTimeOffset periodStartUtc,
        DateTimeOffset periodEndUtc, DateTimeOffset issuedAtUtc, DateTimeOffset dueAtUtc) : base(tenantId)
    {
        if (subscriptionId == Guid.Empty) throw new DomainException("La suscripción de la factura no es válida.");
        if (amount < 0 || decimal.Round(amount, 2) != amount) throw new DomainException("El importe de la factura no es válido.");
        SubscriptionId = subscriptionId;
        PlanCode = planCode;
        PlanName = planName;
        Interval = interval;
        Amount = amount;
        CurrencyCode = currencyCode;
        PeriodStartUtc = periodStartUtc.ToUniversalTime();
        PeriodEndUtc = periodEndUtc.ToUniversalTime();
        IssuedAtUtc = issuedAtUtc.ToUniversalTime();
        DueAtUtc = dueAtUtc.ToUniversalTime();
        Status = SubscriptionInvoiceStatus.Open;
        Number = $"OJ-{IssuedAtUtc:yyyyMMdd}-{Id.ToString("N")[..10].ToUpperInvariant()}";
    }

    public Guid SubscriptionId { get; private set; }
    public string Number { get; private set; } = string.Empty;
    public string PlanCode { get; private set; } = string.Empty;
    public string PlanName { get; private set; } = string.Empty;
    public SubscriptionInterval Interval { get; private set; }
    public decimal Amount { get; private set; }
    public string CurrencyCode { get; private set; } = "DOP";
    public DateTimeOffset PeriodStartUtc { get; private set; }
    public DateTimeOffset PeriodEndUtc { get; private set; }
    public DateTimeOffset IssuedAtUtc { get; private set; }
    public DateTimeOffset DueAtUtc { get; private set; }
    public SubscriptionInvoiceStatus Status { get; private set; }
    public DateTimeOffset? PaidAtUtc { get; private set; }
    public long Revision { get; private set; }

    public void MarkPaid(DateTimeOffset paidAtUtc)
    {
        if (Status == SubscriptionInvoiceStatus.Void) throw new DomainException("La factura anulada no puede marcarse como pagada.");
        if (Status == SubscriptionInvoiceStatus.Paid) return;
        Status = SubscriptionInvoiceStatus.Paid;
        PaidAtUtc = paidAtUtc.ToUniversalTime();
        Revision++;
        MarkUpdated();
    }

    public void Void()
    {
        if (Status == SubscriptionInvoiceStatus.Paid) throw new DomainException("Una factura pagada no se puede anular.");
        Status = SubscriptionInvoiceStatus.Void;
        Revision++;
        MarkUpdated();
    }
}

/// <summary>Payment evidence and reconciliation record. Card data is never stored here.</summary>
public sealed class TenantSubscriptionPayment : TenantEntity
{
    private TenantSubscriptionPayment() { }

    public TenantSubscriptionPayment(Guid tenantId, Guid invoiceId, SubscriptionPaymentMethod method,
        decimal amount, string currencyCode, string reference, DateTimeOffset submittedAtUtc) : base(tenantId)
    {
        if (invoiceId == Guid.Empty) throw new DomainException("Selecciona una factura válida.");
        if (amount <= 0 || decimal.Round(amount, 2) != amount) throw new DomainException("El pago debe ser mayor que cero y tener hasta dos decimales.");
        if (string.IsNullOrWhiteSpace(reference) || reference.Trim().Length > 120) throw new DomainException("Indica una referencia de pago de hasta 120 caracteres.");
        if (string.IsNullOrWhiteSpace(currencyCode) || !System.Text.RegularExpressions.Regex.IsMatch(currencyCode, "^[A-Z]{3}$")) throw new DomainException("La moneda del pago no es válida.");
        InvoiceId = invoiceId;
        Method = method;
        Amount = amount;
        CurrencyCode = currencyCode;
        Reference = reference.Trim();
        SubmittedAtUtc = submittedAtUtc.ToUniversalTime();
        Status = SubscriptionPaymentStatus.AwaitingReview;
    }

    public Guid InvoiceId { get; private set; }
    public SubscriptionPaymentMethod Method { get; private set; }
    public decimal Amount { get; private set; }
    public string CurrencyCode { get; private set; } = "DOP";
    public string Reference { get; private set; } = string.Empty;
    public SubscriptionPaymentStatus Status { get; private set; }
    public DateTimeOffset SubmittedAtUtc { get; private set; }
    public DateTimeOffset? ReviewedAtUtc { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public string? ReviewNote { get; private set; }
    public string? ReceiptNumber { get; private set; }
    public long Revision { get; private set; }

    public void Confirm(Guid reviewerUserId, string? note, DateTimeOffset reviewedAtUtc)
    {
        if (Status != SubscriptionPaymentStatus.AwaitingReview) throw new DomainException("Este pago ya fue revisado.");
        if (reviewerUserId == Guid.Empty) throw new DomainException("No se pudo identificar a la persona que concilia el pago.");
        if (note?.Trim().Length > 240) throw new DomainException("La nota de conciliación no puede superar 240 caracteres.");
        Status = SubscriptionPaymentStatus.Confirmed;
        ReviewedAtUtc = reviewedAtUtc.ToUniversalTime();
        ReviewedByUserId = reviewerUserId;
        ReviewNote = note?.Trim();
        ReceiptNumber = $"REC-{Id.ToString("N")[..12].ToUpperInvariant()}";
        Revision++;
        MarkUpdated();
    }

    public void Reject(Guid reviewerUserId, string note, DateTimeOffset reviewedAtUtc)
    {
        if (Status != SubscriptionPaymentStatus.AwaitingReview) throw new DomainException("Este pago ya fue revisado.");
        if (reviewerUserId == Guid.Empty) throw new DomainException("No se pudo identificar a la persona que revisa el pago.");
        if (string.IsNullOrWhiteSpace(note) || note.Trim().Length > 240) throw new DomainException("Indica el motivo del rechazo, hasta 240 caracteres.");
        Status = SubscriptionPaymentStatus.Rejected;
        ReviewedAtUtc = reviewedAtUtc.ToUniversalTime();
        ReviewedByUserId = reviewerUserId;
        ReviewNote = note.Trim();
        Revision++;
        MarkUpdated();
    }
}
