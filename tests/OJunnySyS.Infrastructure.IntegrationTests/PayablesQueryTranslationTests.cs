using Microsoft.EntityFrameworkCore;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class PayablesQueryTranslationTests
{
    [TestMethod]
    public void OpenPayablesQuery_TranslatesInvoiceAndOrderRemaindersToServerSql()
    {
        var options = new DbContextOptionsBuilder<StoreDbContext>()
            .UseMySQL("Server=localhost;Database=ojunnysys_translation_only;User=root;")
            .Options;
        using var db = new StoreDbContext(options) { CurrentTenantId = Guid.NewGuid() };

        var sql = EfStoreRepository.QueryOpenPayables(db).ToQueryString();

        StringAssert.Contains(sql, "UNION ALL");
        StringAssert.Contains(sql, "SupplierInvoiceId");
        StringAssert.Contains(sql, "InvoiceNumber");
        StringAssert.Contains(sql, "DueDate");
    }
}
