using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class CardNetSubscriptionPaymentIntegrationTests
{
    [TestMethod]
    public async Task Verified_cardnet_session_confirms_invoice_and_activates_the_same_tenant_atomically()
    {
        var (repository, tenant, invoice, now) = await PrepareAsync();
        const string sessionId = "cardnet-session-" + "7f91";
        const string protectedKey = "CfDJ8-opaque-protected-session-key";
        const string orderId = "OJ0123456789ABCDEF01";
        const string transactionId = "123456";
        var payment = await repository.RecordCardNetCheckoutAsync(tenant.Id, null, invoice.Id, sessionId, protectedKey,
            orderId, transactionId, now);

        Assert.AreEqual("CARDNET-" + payment.Id.ToString("N").ToUpperInvariant(), payment.Reference);
        var manual = await repository.GetCardNetCheckoutByPaymentAsync(tenant.Id, payment.Id);
        Assert.IsNotNull(manual);
        Assert.AreEqual(sessionId, manual.SessionId);
        Assert.AreEqual(payment.Id, manual.PaymentId);
        Assert.IsNull(await repository.GetCardNetCheckoutByPaymentAsync(Guid.NewGuid(), payment.Id));
        Assert.IsNull(await repository.GetCardNetCheckoutByPaymentAsync(tenant.Id, Guid.Empty));
        Assert.IsNull(await repository.GetCardNetCheckoutByPaymentAsync(tenant.Id, invoice.Id));
        Assert.IsNull(await repository.GetCardNetCheckoutAsync(tenant.Id, payment.Reference));
        Assert.IsNull(await repository.GetCardNetCheckoutAsync(tenant.Id, payment.Id.ToString("D")));
        Assert.IsNull(await repository.GetCardNetCheckoutAsync(tenant.Id, sessionId.ToUpperInvariant()));
        Assert.IsNull(await repository.GetCardNetCheckoutAsync(tenant.Id, sessionId + " "));
        var stored = await repository.GetCardNetCheckoutAsync(tenant.Id, sessionId);

        Assert.IsNotNull(stored);
        Assert.AreEqual(protectedKey, stored.ProtectedSessionKey);
        Assert.AreEqual(orderId, stored.OrderId);
        Assert.AreEqual(transactionId, stored.TransactionId);
        var confirmed = await repository.ConfirmCardNetPaymentAsync(tenant.Id, null, sessionId,
            new CardNetHostedTransactionResult(orderId, transactionId, "00", "00", "009876", "000000001234"), now.AddMinutes(1));

        Assert.AreEqual(SubscriptionPaymentStatus.Confirmed, confirmed.Status);
        Assert.IsNotNull(confirmed.ReceiptNumber);
        var summary = await repository.GetTenantBillingAsync(tenant.Id);
        Assert.IsNotNull(summary);
        Assert.AreEqual(SubscriptionStatus.Active, summary.Status);
        Assert.AreEqual(SubscriptionInvoiceStatus.Paid, summary.Invoices.Single(x => x.Id == invoice.Id).Status);
        Assert.AreEqual(SubscriptionPaymentStatus.Confirmed, summary.Payments.Single(x => x.InvoiceNumber == invoice.Number).Status);
        var completedCheckout = await repository.GetCardNetCheckoutAsync(tenant.Id, sessionId);
        Assert.IsNotNull(completedCheckout);
        Assert.IsNull(completedCheckout.ProtectedSessionKey);
        Assert.AreEqual(SubscriptionPaymentStatus.Confirmed, completedCheckout.Status);
        var manualRepeat = await repository.GetCardNetCheckoutByPaymentAsync(tenant.Id, payment.Id);
        Assert.IsNotNull(manualRepeat);
        Assert.IsNull(manualRepeat.ProtectedSessionKey);
        Assert.AreEqual(confirmed.ReceiptNumber, manualRepeat.PaymentSummary.ReceiptNumber);

        var repeated = await repository.ConfirmCardNetPaymentAsync(tenant.Id, null, sessionId,
            new CardNetHostedTransactionResult(orderId, transactionId, "00", "00", "009876", "000000001234"), now.AddMinutes(2));
        Assert.AreEqual(confirmed.ReceiptNumber, repeated.ReceiptNumber);
        Assert.AreEqual(1, (await repository.GetTenantBillingAsync(tenant.Id))!.Payments.Count(x => x.Status == SubscriptionPaymentStatus.Confirmed));
    }

    private static async Task<(EfSubscriptionBillingRepository Repository, Tenant Tenant,
        TenantSubscriptionInvoice Invoice, DateTimeOffset Now)> PrepareAsync()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var now = DateTimeOffset.UtcNow;
        var tenant = new Tenant("CardNET " + suffix, "cardnet-" + suffix,
            "cardnet-" + suffix + "@example.test", "America/Santo_Domingo");
        var plan = new TenantPlan("cn-" + suffix[..10], "CardNET test", 1250m, "DOP");
        var subscription = new TenantSubscription(tenant.Id, plan, SubscriptionInterval.Monthly, now);
        var invoice = subscription.CreateInvoice(now, now.AddDays(7));

        await using (var migrationDb = new StoreDbContext(options))
            await migrationDb.Database.MigrateAsync();
        await using (var seedDb = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            seedDb.Tenants.Add(tenant);
            seedDb.TenantPlans.Add(plan);
            seedDb.TenantSubscriptions.Add(subscription);
            seedDb.TenantSubscriptionInvoices.Add(invoice);
            await seedDb.SaveChangesAsync();
        }

        var repository = new EfSubscriptionBillingRepository(new TestContextFactory(options));
        return (repository, tenant, invoice, now);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Lost_return_must_not_open_a_second_checkout_after_lookup_expires(bool readBeforeRetry)
    {
        var (repository, tenant, invoice, now) = await PrepareAsync();
        var local = new LocalProvider(tenant.Id);
        var service = new TenantSubscriptionBillingService(repository, local, local, local);
        var callback = new Uri("https://example.invalid/return");
        var request = new StartCardNetCheckoutRequest(invoice.Id, callback, callback);
        var session = local.AuthorizeWithoutReturn();
        const string order = "OJ000000000000000068";
        var payment = await repository.RecordCardNetCheckoutAsync(tenant.Id, null, invoice.Id,
            session, "test-marker", order, "000068", now.AddMinutes(-31));
        if (readBeforeRetry)
        {
            try { await service.VerifyCardNetPaymentAsync(payment.Id); }
            catch (DomainException) { /* No decisive provider evidence. */ }
        }

        async Task<bool> RetryAsync()
        {
            try { await service.StartCardNetCheckoutAsync(request); return true; }
            catch (DomainException) { return false; }
        }
        var attempts = await Task.WhenAll(RetryAsync(), RetryAsync());
        var lookup = await repository.GetCardNetCheckoutAsync(tenant.Id, session);
        Assert.IsNotNull(lookup);
        var state = await repository.GetTenantBillingAsync(tenant.Id);
        Assert.IsNotNull(state);
        var observed = $"authorized={local.Authorized}, created={local.Created}, launches={attempts.Count(x => x)}, " +
            $"payments={state.Payments.Count}, first={lookup.Status}, receipts={state.Payments.Count(x => x.ReceiptNumber != null)}";
        Assert.AreEqual("authorized=1, created=0, launches=0, payments=1, first=AwaitingReview, receipts=0", observed);
        Assert.AreEqual(SubscriptionInvoiceStatus.Open, state.Invoices.Single().Status);
        Assert.AreEqual(SubscriptionStatus.PendingPayment, state.Status);
        Assert.AreEqual(order, lookup.OrderId);
        Assert.AreEqual("000068", lookup.TransactionId);
        Assert.AreEqual(session, lookup.SessionId);
        Assert.IsNull(await repository.GetCardNetCheckoutAsync(Guid.NewGuid(), session));
        await Assert.ThrowsExactlyAsync<DomainException>(() => repository.RecordCardNetCheckoutAsync(tenant.Id,
            null, invoice.Id, Guid.NewGuid().ToString("N"), "marker", order, "000070", now));
        await Assert.ThrowsExactlyAsync<DomainException>(() => repository.ReviewPaymentAsync(payment.Id,
            Guid.NewGuid(), true, "manual", now));
        await Assert.ThrowsExactlyAsync<DomainException>(() => repository.SubmitPaymentAsync(tenant.Id, null,
            invoice.Id, SubscriptionPaymentMethod.BankTransfer, invoice.Amount, invoice.CurrencyCode, "manual", now));
    }

    [TestMethod]
    public async Task Lookup_failures_hold_the_invoice_until_a_matching_decline_allows_a_new_attempt()
    {
        var (repository, tenant, invoice, now) = await PrepareAsync();
        var local = new LocalProvider(tenant.Id);
        var service = new TenantSubscriptionBillingService(repository, local, local, local);
        var callback = new Uri("https://example.invalid/return");
        var request = new StartCardNetCheckoutRequest(invoice.Id, callback, callback);
        var launch = await service.StartCardNetCheckoutAsync(request);
        var stored = await repository.GetCardNetCheckoutAsync(tenant.Id, launch.SessionId);
        Assert.IsNotNull(stored);
        var decline = new CardNetHostedTransactionResult(stored.OrderId, stored.TransactionId, "05", "05", null, null);

        foreach (Func<CardNetHostedTransactionResult> response in new Func<CardNetHostedTransactionResult>[]
        {
            () => throw new HttpRequestException("test-marker", null, System.Net.HttpStatusCode.NotFound),
            () => throw new TaskCanceledException("test-marker"),
            () => throw new System.Text.Json.JsonException("test-marker"),
            () => decline with { OrderId = "foreign" },
            () => decline with { TransactionId = "unknown" },
            () => decline with { ResponseCode = null, RemoteResponseCode = null },
            () => decline with { ResponseCode = "00", RemoteResponseCode = "00" },
            () => decline with { ResponseCode = "00" },
            () => decline with { AuthorizationCode = "conflict" },
            () => decline with { ResponseCode = "68", RemoteResponseCode = "68" },
        })
        {
            local.Lookup = response;
            var failure = await Assert.ThrowsExactlyAsync<DomainException>(() =>
                service.VerifyCardNetCheckoutAsync(launch.SessionId));
            Assert.AreEqual(TenantSubscriptionPayment.CardNetPendingMessage, failure.Message);
            await Assert.ThrowsExactlyAsync<DomainException>(() => service.StartCardNetCheckoutAsync(request));
            Assert.AreEqual(1, local.Created);
            var state = await repository.GetTenantBillingAsync(tenant.Id);
            Assert.IsNotNull(state);
            Assert.AreEqual(SubscriptionStatus.PendingPayment, state.Status);
            Assert.AreEqual(SubscriptionInvoiceStatus.Open, state.Invoices.Single().Status);
            Assert.AreEqual(SubscriptionPaymentStatus.AwaitingReview, state.Payments.Single().Status);
            Assert.IsNull(state.Payments.Single().ReceiptNumber);
        }

        local.Lookup = () => decline;
        var rejected = await service.VerifyCardNetPaymentAsync(stored.PaymentId);
        Assert.AreEqual(SubscriptionPaymentStatus.Rejected, rejected.Status);
        Assert.IsNull(rejected.ReceiptNumber);
        var next = await service.StartCardNetCheckoutAsync(request);
        Assert.AreNotEqual(launch.SessionId, next.SessionId);
        Assert.AreEqual(2, local.Created);
        var second = await repository.GetCardNetCheckoutAsync(tenant.Id, next.SessionId);
        Assert.IsNotNull(second);
        local.Lookup = () => new CardNetHostedTransactionResult(second.OrderId, second.TransactionId,
            "00", "00", "000068", "000000000068");
        var approved = await service.VerifyCardNetCheckoutAsync(next.SessionId);
        Assert.AreEqual(SubscriptionPaymentStatus.Confirmed, approved.Status);
        Assert.IsNotNull(approved.ReceiptNumber);
        Assert.AreEqual(approved.ReceiptNumber, (await service.VerifyCardNetCheckoutAsync(next.SessionId)).ReceiptNumber);
        Assert.AreEqual(1, (await repository.GetTenantBillingAsync(tenant.Id))!.Payments.Count(x => x.ReceiptNumber != null));
    }

    [TestMethod]
    public async Task Concurrent_checkout_records_are_serialized_and_an_old_timeout_is_still_unresolved()
    {
        var (repository, tenant, invoice, now) = await PrepareAsync();
        async Task<SubscriptionPaymentSummary?> TryRecordAsync(string transaction)
        {
            try
            {
                return await repository.RecordCardNetCheckoutAsync(tenant.Id, null, invoice.Id, Guid.NewGuid().ToString("N"),
                    "test-marker", "OJ000000000000000068", transaction, now.AddMinutes(-32));
            }
            catch (DomainException) { return null; }
        }
        var attempts = await Task.WhenAll(TryRecordAsync("000071"), TryRecordAsync("000072"));
        var first = attempts.Single(x => x != null)!;
        var options = new DbContextOptionsBuilder<StoreDbContext>()
            .UseMySQL(IntegrationTestDatabase.GetConnectionString()!).Options;
        await using (var db = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            var legacy = await db.TenantSubscriptionPayments.SingleAsync(x => x.Id == first.Id);
            db.Entry(legacy).Property(x => x.Status).CurrentValue = SubscriptionPaymentStatus.Rejected;
            db.Entry(legacy).Property(x => x.ReviewNote).CurrentValue =
                "La sesión CardNET expiró sin confirmación. Inicia un nuevo intento desde la factura.";
            db.Entry(legacy).Property(x => x.ReviewedAtUtc).CurrentValue = now.AddMinutes(-2);
            db.Entry(legacy).Property(x => x.CardNetSessionKeyProtected).CurrentValue = null;
            await db.SaveChangesAsync();
        }
        var checkout = await repository.GetCardNetCheckoutByPaymentAsync(tenant.Id, first.Id);
        Assert.IsNotNull(checkout);
        Assert.AreEqual(SubscriptionPaymentStatus.AwaitingReview, checkout.Status);
        Assert.IsNull(checkout.PaymentSummary.ReviewNote);
        Assert.IsNull(checkout.PaymentSummary.ReviewedAtUtc);
        await Assert.ThrowsExactlyAsync<DomainException>(() => repository.GetCardNetInvoiceAsync(tenant.Id, invoice.Id));
        Assert.IsNull(await TryRecordAsync("000073"));
        Assert.AreEqual(1, (await repository.GetTenantBillingAsync(tenant.Id))!.Payments.Count);
    }

    private sealed class LocalProvider(Guid tenant) : ITenantContext, ISecretProtector, ICardNetHostedCheckoutGateway
    {
        public Guid? CurrentTenantId => tenant;
        public Guid? CurrentUserId => null;
        public Guid GetRequiredTenantId() => tenant;
        public void SetTenantId(Guid? tenantId) => throw new NotSupportedException();
        public string Protect(Guid tenantId, string plaintext) => "test-marker";
        public string Unprotect(Guid tenantId, string protectedValue) => "test-marker";
        public bool IsEnabled => true;
        public Uri GetAuthorizationUri() => new("https://example.invalid/authorize");
        public Func<CardNetHostedTransactionResult> Lookup { get; set; } = () => throw new InvalidOperationException("404");
        public int Created;
        public int Authorized;
        public string AuthorizeWithoutReturn()
        {
            Interlocked.Increment(ref Authorized);
            return Guid.NewGuid().ToString("N");
        }
        public Task<CardNetHostedSession> CreateSessionAsync(CardNetHostedSessionRequest request, CancellationToken ct = default)
        {
            Interlocked.Increment(ref Created);
            return Task.FromResult(new CardNetHostedSession(Guid.NewGuid().ToString("N"), "test-marker"));
        }
        public Task<CardNetHostedTransactionResult> GetTransactionResultAsync(string sessionId, string sessionKey,
            CancellationToken ct = default) => Task.FromResult(Lookup());
    }


    private sealed class TestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new StoreDbContext(options));
    }
}
