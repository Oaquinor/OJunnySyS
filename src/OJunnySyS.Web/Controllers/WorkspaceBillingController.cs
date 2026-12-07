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

    private async Task<WorkspaceBillingPageModel> BuildPageAsync(string? notice, string? error, CancellationToken cancellationToken)
    {
        var subscription = await billing.GetMyBillingAsync(cancellationToken);
        var plans = subscription is null ? await billing.GetAvailablePlansAsync(cancellationToken) : [];
        return new WorkspaceBillingPageModel(subscription, plans, notice, error);
    }
}

public sealed record WorkspaceBillingPageModel(
    TenantSubscriptionBillingSummary? Subscription,
    IReadOnlyList<TenantPlanSummary> Plans,
    string? Notice,
    string? Error);
