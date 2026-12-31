using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Web.Controllers;

[Authorize(Roles = "Administrator")]
[Route("app/workspace/billing")]
public sealed class WorkspaceBillingController(
    TenantSubscriptionBillingService billing,
    AuditLogService audit,
    ITenantContext tenantContext,
    IConfiguration configuration,
    ILogger<WorkspaceBillingController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = await BuildPageAsync(TempData["BillingNotice"] as string, TempData["BillingError"] as string, cancellationToken);
        try
        {
            await audit.RecordSensitiveReadAsync(new SensitiveReadRequest(tenantContext.GetRequiredTenantId(),
                SensitiveReadKind.SubscriptionBillingPage), cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo auditar la lectura de facturación de la empresa.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                "No se pudo registrar el acceso a Plan y facturas. Vuelve a intentarlo.");
        }
        return View("~/Views/Workspace/Billing.cshtml", model);
    }

    [HttpPost("start")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(string planCode, SubscriptionInterval interval, CancellationToken cancellationToken)
    {
        try
        {
            await billing.StartAsync(new StartTenantSubscriptionRequest(planCode, interval), cancellationToken);
            TempData["BillingNotice"] = "Se generó la factura. Reporta la transferencia para activar el plan.";
        }
        catch (DomainException ex) { TempData["BillingError"] = ex.Message; }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo iniciar la suscripción.");
            TempData["BillingError"] = "No se pudo iniciar la suscripción. Inténtalo de nuevo.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("transfer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReportTransfer(Guid invoiceId, decimal amount, string currencyCode, string reference,
        CancellationToken cancellationToken)
    {
        try
        {
            await billing.SubmitPaymentAsync(new SubmitSubscriptionPaymentRequest(invoiceId,
                SubscriptionPaymentMethod.BankTransfer, amount, currencyCode, reference), cancellationToken);
            TempData["BillingNotice"] = "La transferencia quedó enviada para conciliación.";
        }
        catch (DomainException ex) { TempData["BillingError"] = ex.Message; }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo registrar la referencia de transferencia para la factura {InvoiceId}.", invoiceId);
            TempData["BillingError"] = "No se pudo registrar la transferencia. Inténtalo de nuevo.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("cardnet/checkout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartCardNetCheckout(Guid invoiceId, CancellationToken cancellationToken)
    {
        try
        {
            if (!Uri.TryCreate(configuration["CardNet:PublicBaseUrl"], UriKind.Absolute, out var publicBaseUrl))
                throw new DomainException("Configura la URL pública de retorno de CardNET antes de habilitar pagos con tarjeta.");
            var returnUrl = new Uri(publicBaseUrl, "/app/workspace/billing/cardnet/return");
            var checkout = await billing.StartCardNetCheckoutAsync(
                new StartCardNetCheckoutRequest(invoiceId, returnUrl, returnUrl), cancellationToken);
            return View("~/Views/Workspace/CardNetCheckout.cshtml", new CardNetCheckoutPageModel(
                checkout.AuthorizationUri, checkout.SessionId, checkout.InvoiceNumber, checkout.Amount,
                checkout.CurrencyCode));
        }
        catch (DomainException ex) { TempData["BillingError"] = ex.Message; }
        catch (Exception ex)
        {
            logger.LogError("No se pudo iniciar el checkout de suscripción CardNET ({ErrorType}).", ex.GetType().Name);
            TempData["BillingError"] = "No se pudo iniciar el pago. Comprueba el estado de la factura en Plan y facturas.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("cardnet/return")]
    public async Task<IActionResult> ReturnFromCardNet([FromQuery(Name = "SESSION")] string? sessionId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sessionId)) throw new DomainException("CardNET no devolvió el identificador de sesión.");
            var payment = await billing.VerifyCardNetCheckoutAsync(sessionId, cancellationToken);
            TempData[payment.Status == SubscriptionPaymentStatus.Confirmed ? "BillingNotice" : "BillingError"] =
                payment.Status == SubscriptionPaymentStatus.Confirmed
                    ? $"Pago CardNET confirmado. Recibo {payment.ReceiptNumber}. La suscripción está activa."
                    : "CardNET no aprobó el pago. La factura sigue abierta y el plan no se activó.";
        }
        catch (DomainException ex) { TempData["BillingError"] = ex.Message; }
        catch (Exception ex)
        {
            logger.LogError("No se pudo verificar el resultado de retorno de CardNET ({ErrorType}).", ex.GetType().Name);
            TempData["BillingError"] = TenantSubscriptionPayment.CardNetPendingMessage;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("cardnet/verify")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyCardNetPayment([FromForm] Guid paymentId, CancellationToken cancellationToken)
    {
        try
        {
            var payment = await billing.VerifyCardNetPaymentAsync(paymentId, cancellationToken);
            TempData[payment.Status == SubscriptionPaymentStatus.Confirmed ? "BillingNotice" : "BillingError"] =
                payment.Status == SubscriptionPaymentStatus.Confirmed
                    ? $"Pago CardNET confirmado. Recibo {payment.ReceiptNumber}. La suscripción está activa."
                    : "CardNET no aprobó el pago. La factura sigue abierta y el plan no se activó.";
        }
        catch (DomainException ex) { TempData["BillingError"] = ex.Message; }
        catch (Exception ex)
        {
            logger.LogError("No se pudo verificar el pago CardNET desde Plan y facturas ({ErrorType}).", ex.GetType().Name);
            TempData["BillingError"] = TenantSubscriptionPayment.CardNetPendingMessage;
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task<WorkspaceBillingPageModel> BuildPageAsync(string? notice, string? error, CancellationToken cancellationToken)
    {
        var subscription = await billing.GetMyBillingAsync(cancellationToken);
        var plans = subscription is null ? await billing.GetAvailablePlansAsync(cancellationToken) : [];
        return new WorkspaceBillingPageModel(subscription, plans, notice, error, billing.IsCardNetCheckoutEnabled);
    }
}

public sealed record WorkspaceBillingPageModel(
    TenantSubscriptionBillingSummary? Subscription,
    IReadOnlyList<TenantPlanSummary> Plans,
    string? Notice,
    string? Error,
    bool CardNetEnabled);

public sealed record CardNetCheckoutPageModel(Uri AuthorizationUri, string SessionId, string InvoiceNumber,
    decimal Amount, string CurrencyCode);
