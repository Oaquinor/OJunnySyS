using Microsoft.EntityFrameworkCore;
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
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var now = DateTimeOffset.UtcNow;
        var tenant = new Tenant("CardNET " + suffix, "cardnet-" + suffix,
            "cardnet-" + suffix + "@example.test", "America/Santo_Domingo");
        var plan = new TenantPlan("cardnet-test", "CardNET test", 1250m, "DOP");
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
        const string sessionId = "cardnet-session-" + "7f91";
        const string protectedKey = "CfDJ8-opaque-protected-session-key";
        const string orderId = "OJ0123456789ABCDEF01";
        const string transactionId = "123456";
        await repository.RecordCardNetCheckoutAsync(tenant.Id, null, invoice.Id, sessionId, protectedKey,
            orderId, transactionId, now);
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

        var repeated = await repository.ConfirmCardNetPaymentAsync(tenant.Id, null, sessionId,
            new CardNetHostedTransactionResult(orderId, transactionId, "00", "00", "009876", "000000001234"), now.AddMinutes(2));
        Assert.AreEqual(confirmed.ReceiptNumber, repeated.ReceiptNumber);
        Assert.AreEqual(1, (await repository.GetTenantBillingAsync(tenant.Id))!.Payments.Count(x => x.Status == SubscriptionPaymentStatus.Confirmed));
    }

    private sealed class TestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new StoreDbContext(options));
    }
}
