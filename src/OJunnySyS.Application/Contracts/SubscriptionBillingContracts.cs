using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Application.Contracts;

public sealed record SubscriptionInvoiceSummary(Guid Id, Guid TenantId, string TenantName, Guid SubscriptionId,
    string Number, string PlanName, decimal Amount, string CurrencyCode, DateTimeOffset PeriodStartUtc,
    DateTimeOffset PeriodEndUtc, DateTimeOffset IssuedAtUtc, DateTimeOffset DueAtUtc,
    SubscriptionInvoiceStatus Status, DateTimeOffset? PaidAtUtc);

public sealed record SubscriptionPaymentSummary(Guid Id, Guid TenantId, string TenantName, string InvoiceNumber,
    SubscriptionPaymentMethod Method, decimal Amount, string CurrencyCode, string Reference,
    SubscriptionPaymentStatus Status, DateTimeOffset SubmittedAtUtc, DateTimeOffset? ReviewedAtUtc,
    string? ReviewNote, string? ReceiptNumber);

public sealed record TenantSubscriptionBillingSummary(Guid Id, Guid TenantId, string TenantName, string OwnerEmail,
    string PlanCode, string PlanName, SubscriptionInterval Interval, decimal Price, string CurrencyCode,
    SubscriptionStatus Status, DateTimeOffset CurrentPeriodStartUtc, DateTimeOffset CurrentPeriodEndUtc,
    IReadOnlyList<SubscriptionInvoiceSummary> Invoices, IReadOnlyList<SubscriptionPaymentSummary> Payments);

public sealed record PlatformBillingPage(IReadOnlyList<TenantPlanSummary> Plans,
    IReadOnlyList<TenantSubscriptionBillingSummary> Subscriptions);

public sealed record StartTenantSubscriptionRequest(string PlanCode, SubscriptionInterval Interval);
public sealed record SubmitSubscriptionPaymentRequest(Guid InvoiceId, SubscriptionPaymentMethod Method,
    decimal Amount, string CurrencyCode, string Reference);
public sealed record ReviewSubscriptionPaymentRequest(Guid PaymentId, bool Confirm, string? Note);
