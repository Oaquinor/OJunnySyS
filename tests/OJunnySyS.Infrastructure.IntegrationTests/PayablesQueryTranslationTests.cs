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

        var payableSql = EfPayablesRepository.QueryOpenPayables(db).ToQueryString();
        var grniSql = EfPayablesRepository.QueryOpenGrni(db).ToQueryString();

        StringAssert.Contains(payableSql, "SupplierInvoiceId");
        StringAssert.Contains(payableSql, "SupplierCreditNotes");
        StringAssert.Contains(payableSql, "SupplierCreditApplications");
        StringAssert.Contains(payableSql, "InvoiceNumber");
        StringAssert.Contains(payableSql, "DueDate");
        StringAssert.Contains(grniSql, "PurchaseOrderLines");
        StringAssert.Contains(grniSql, "SupplierInvoices");
        StringAssert.Contains(grniSql, "TenantId");
    }
}
