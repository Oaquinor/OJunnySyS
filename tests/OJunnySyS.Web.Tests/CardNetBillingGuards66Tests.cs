using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Web.Controllers;
using OJunnySyS.Web.Identity;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class CardNetBillingGuards66Tests
{
    [TestMethod]
    [DataRow(false, SubscriptionInvoiceStatus.Open, 65000, "El pago con tarjeta aún no está habilitado.")]
    [DataRow(true, SubscriptionInvoiceStatus.Paid, 65000, "Solo puedes pagar facturas abiertas.")]
    [DataRow(true, SubscriptionInvoiceStatus.Open, 65001, "El importe de la factura no se puede procesar con CardNET.")]
    public async Task A0902_Stops_before_checkout_for_disabled_card_paid_invoice_or_fractional_cent(
        bool enabled, SubscriptionInvoiceStatus status, int thousandths, string error)
    {
        var fixture = new BillingFixture(enabled);
        var invoice = new CardNetInvoiceForCheckout(Guid.NewGuid(), "QA-66", thousandths / 1000m, "DOP", status);
        fixture.Invoice = invoice;

        var result = await fixture.Controller.StartCardNetCheckout(invoice.InvoiceId, CancellationToken.None);

        fixture.AssertFeedback(result, "BillingError", error);
        Assert.AreEqual(enabled ? 1 : 0, fixture.Reads.Count);
        if (enabled)
            Assert.AreEqual((nameof(ISubscriptionBillingRepository.GetCardNetInvoiceAsync), fixture.Tenant, (object)invoice.InvoiceId),
                fixture.Reads.Single());
    }

    [TestMethod]
    [DataRow("approved", "BillingNotice", "Pago CardNET confirmado. Recibo REC-66. La suscripción está activa.")]
    [DataRow("declined", "BillingError", "CardNET no aprobó el pago. La factura sigue abierta y el plan no se activó.")]
    [DataRow("expired", "BillingError", TenantSubscriptionPayment.CardNetPendingMessage)]
    [DataRow("foreign", "BillingError", "No se encontró una sesión CardNET pendiente de esta empresa.")]
    [DataRow("incomplete", "BillingError", TenantSubscriptionPayment.CardNetPendingMessage)]
    public async Task A0904_Rechecks_stored_result_or_explains_why_verification_is_unavailable(
        string scenario, string expectedKey, string expectedMessage)
    {
        var fixture = new BillingFixture(true);
        var session = "ensayo-local-66";
        var state = scenario switch
        {
            "approved" => SubscriptionPaymentStatus.Confirmed,
            "declined" => SubscriptionPaymentStatus.Rejected,
            _ => SubscriptionPaymentStatus.AwaitingReview
        };
        var started = DateTimeOffset.UtcNow.AddMinutes(scenario == "expired" ? -60 : -1);
        var id = Guid.NewGuid();
        var payment = new SubscriptionPaymentSummary(id, scenario == "foreign" ? Guid.NewGuid() : fixture.Tenant,
            "Empresa de prueba", "QA-66", SubscriptionPaymentMethod.Cardnet, 65m, "DOP",
            "CARDNET-" + id.ToString("N").ToUpperInvariant(), state, started,
            state == SubscriptionPaymentStatus.AwaitingReview ? null : DateTimeOffset.UtcNow, null,
            state == SubscriptionPaymentStatus.Confirmed ? "REC-66" : null);
        fixture.Checkout = new CardNetPendingCheckout(payment.Id, Guid.NewGuid(), session, null, "QA-66", "000066",
            payment.Amount, payment.CurrencyCode, state, started, payment);

        var result = await fixture.Controller.VerifyCardNetPayment(payment.Id, CancellationToken.None);

        fixture.AssertFeedback(result, expectedKey, expectedMessage);
        Assert.AreEqual((nameof(ISubscriptionBillingRepository.GetCardNetCheckoutByPaymentAsync), fixture.Tenant, (object)payment.Id),
            fixture.Reads.Single());
    }

    [TestMethod]
    public async Task A0904_Invalid_manual_id_never_looks_up_a_session()
    {
        var fixture = new BillingFixture(true);
        var result = await fixture.Controller.VerifyCardNetPayment(Guid.Empty, CancellationToken.None);
        fixture.AssertFeedback(result, "BillingError", "Selecciona un pago CardNET válido.");
        Assert.HasCount(0, fixture.Reads);
    }

    [TestMethod]
    [DataRow("session")]
    [DataRow("reference")]
    [DataRow("id")]
    [DataRow("case")]
    public async Task A0904_Return_only_checks_the_exact_provider_session(string source)
    {
        var fixture = new BillingFixture(true);
        var id = Guid.NewGuid();
        const string session = "Local-67-CaseSensitive";
        var now = DateTimeOffset.UtcNow;
        var payment = new SubscriptionPaymentSummary(id, fixture.Tenant, "Empresa de prueba", "QA-67",
            SubscriptionPaymentMethod.Cardnet, 65m, "DOP", "CARDNET-" + id.ToString("N").ToUpperInvariant(),
            SubscriptionPaymentStatus.Confirmed, now, now, null, "REC-67");
        fixture.Checkout = new CardNetPendingCheckout(id, Guid.NewGuid(), session, null, "QA-67", "000067",
            payment.Amount, payment.CurrencyCode, payment.Status, now, payment);
        var input = source switch
        {
            "reference" => payment.Reference,
            "id" => id.ToString("D"),
            "case" => session.ToUpperInvariant(),
            _ => session
        };

        var result = await fixture.Controller.ReturnFromCardNet(input, CancellationToken.None);
        if (source == "session")
            fixture.AssertFeedback(result, "BillingNotice", "Pago CardNET confirmado. Recibo REC-67. La suscripción está activa.");
        else
            fixture.AssertFeedback(result, "BillingError", "No se encontró una sesión CardNET pendiente de esta empresa.");
        Assert.AreEqual((nameof(ISubscriptionBillingRepository.GetCardNetCheckoutAsync), fixture.Tenant, (object)input),
            fixture.Reads.Single());
    }

    // Calls the real controller and billing service. No HTTP client, remote responses, credentials or database.
    private sealed class BillingFixture
    {
        public Guid Tenant { get; } = Guid.NewGuid();
        public CardNetInvoiceForCheckout? Invoice { get; set; }
        public CardNetPendingCheckout? Checkout { get; set; }
        public WorkspaceBillingController Controller { get; }
        public List<(string Method, Guid TenantId, object Id)> Reads { get; } = [];
        private readonly List<string> _unexpected = [];

        public BillingFixture(bool enabled)
        {
            var tenant = new TenantContext();
            tenant.SetTenantId(Tenant);
            var service = new TenantSubscriptionBillingService(Port<ISubscriptionBillingRepository>(), tenant,
                Port<ICardNetHostedCheckoutGateway>(), Port<ISecretProtector>());
            var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
            configuration["CardNet:PublicBaseUrl"] = "https://127.0.0.1";
            Controller = new WorkspaceBillingController(service, new AuditLogService(Port<IAuditLogRepository>()),
                tenant, configuration, NullLogger<WorkspaceBillingController>.Instance)
            {
                TempData = new TempDataDictionary(new DefaultHttpContext(), Port<ITempDataProvider>())
            };

            T Port<T>() where T : class
            {
                var port = DispatchProxy.Create<T, ReadOnlyPort>();
                ((ReadOnlyPort)(object)port).Read = (method, args) =>
                {
                    if (typeof(T) == typeof(ITempDataProvider) && method == nameof(ITempDataProvider.LoadTempData))
                        return new Dictionary<string, object>();
                    if (typeof(T) == typeof(ICardNetHostedCheckoutGateway) && method == "get_IsEnabled") return enabled;
                    if (typeof(T) == typeof(ISubscriptionBillingRepository))
                    {
                        Reads.Add((method, (Guid)args[0]!, args[1]!));
                        if (method == nameof(ISubscriptionBillingRepository.GetCardNetInvoiceAsync))
                            return Task.FromResult(Equals(args[0], Tenant) && Equals(args[1], Invoice?.InvoiceId) ? Invoice : null);
                        if (method == nameof(ISubscriptionBillingRepository.GetCardNetCheckoutByPaymentAsync))
                            return Task.FromResult(Equals(args[0], Checkout?.PaymentSummary.TenantId) &&
                                Equals(args[1], Checkout?.PaymentId) ? Checkout : null);
                        if (method == nameof(ISubscriptionBillingRepository.GetCardNetCheckoutAsync))
                            return Task.FromResult(Equals(args[0], Checkout?.PaymentSummary.TenantId) &&
                                Equals(args[1], Checkout?.SessionId) ? Checkout : null);
                    }
                    _unexpected.Add(method);
                    throw new InvalidOperationException(method);
                };
                return port;
            }
        }

        public void AssertFeedback(IActionResult result, string key, string message)
        {
            Assert.HasCount(0, _unexpected);
            Assert.IsTrue(result is RedirectToActionResult { ActionName: nameof(WorkspaceBillingController.Index) });
            Assert.HasCount(1, Controller.TempData);
            Assert.AreEqual(message, Controller.TempData.Peek(key) as string);
        }
    }

    public class ReadOnlyPort : DispatchProxy
    {
        public Func<string, object?[], object> Read { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            Read(targetMethod!.Name, args ?? []);
    }
}
