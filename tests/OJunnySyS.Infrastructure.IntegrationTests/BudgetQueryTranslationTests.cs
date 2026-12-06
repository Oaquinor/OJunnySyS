using Microsoft.EntityFrameworkCore;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class BudgetQueryTranslationTests
{
    [TestMethod]
    public void Budget_execution_and_commitment_aggregations_translate_to_tenant_scoped_mysql_sql()
    {
        var options = new DbContextOptionsBuilder<StoreDbContext>()
            .UseMySQL("Server=localhost;Database=ojunnysys_translation_only;User=root;")
            .Options;
        using var db = new StoreDbContext(options) { CurrentTenantId = Guid.NewGuid() };

        var executionSql = EfBudgetRepository.QueryExecutedAmounts(db, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)).ToQueryString();
        var commitmentSql = EfBudgetRepository.QueryCommittedAmounts(db, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)).ToQueryString();

        StringAssert.Contains(executionSql, "JournalEntryLines");
        StringAssert.Contains(executionSql, "JournalEntries");
        StringAssert.Contains(executionSql, "ChartAccounts");
        StringAssert.Contains(executionSql, "TenantId");
        StringAssert.Contains(commitmentSql, "ExpenseApprovalRequests");
        StringAssert.Contains(commitmentSql, "ExpenseId");
        StringAssert.Contains(commitmentSql, "ExpenseAccountId");
        StringAssert.Contains(commitmentSql, "TenantId");
    }
}
