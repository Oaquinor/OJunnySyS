using Microsoft.EntityFrameworkCore;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class PayablesQueryTranslationTests
{
    [TestMethod]
    public void PayablesAndGrniQueries_TranslateToServerSql()
    {
        var options = new DbContextOptionsBuilder<StoreDbContext>()
            .UseMySQL("Server=localhost;Database=ojunnysys_translation_only;User=root;")
            .Options;
        using var db = new StoreDbContext(options) { CurrentTenantId = Guid.NewGuid() };

        var date = new DateOnly(2026, 12, 11);
        var endUtc = new DateTimeOffset(2026, 12, 12, 4, 0, 0, TimeSpan.Zero);
        var payableSql = EfPayablesRepository.QueryInvoiceBalances(db, date, endUtc).ToQueryString();
        var grniSql = EfPayablesRepository.QueryGrniSnapshots(db, date, endUtc).ToQueryString();

        StringAssert.Contains(payableSql, "SupplierInvoiceId");
        StringAssert.Contains(payableSql, "SupplierCreditNotes");
        StringAssert.Contains(payableSql, "SupplierCreditApplications");
        StringAssert.Contains(payableSql, "InvoiceNumber");
        StringAssert.Contains(payableSql, "DueDate");
        StringAssert.Contains(grniSql, "PurchaseOrderLines");
        StringAssert.Contains(grniSql, "SupplierInvoices");
        StringAssert.Contains(grniSql, "TenantId");
        StringAssert.Contains(payableSql, "JournalEntries");
        StringAssert.Contains(grniSql, "PurchaseReceiptBatches");
        StringAssert.Contains(grniSql, "EntryDate");
    }
}
