using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class ExpenseTests
{
    [TestMethod]
    public void Paid_bank_expense_snapshots_accounts_and_calculates_tax()
    {
        var tenantId = Guid.NewGuid();
        var expenseAccount = new ChartAccount(tenantId, "5100", "Servicios profesionales", AccountType.Expense);
        var bankAccount = new ChartAccount(tenantId, "1010", "Banco principal", AccountType.Asset);
        var transfer = new TenantPaymentMethod(tenantId, "transfer", "Transferencia", PaymentMethodType.Transfer,
            ledgerAccountId: bankAccount.Id);

        var expense = new Expense(tenantId, "G-20261202-00001", Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 12, 2), "Servicio de contabilidad", Guid.NewGuid(), "Asesoría Uno",
            "FAC-82", Guid.NewGuid(), 0.18m, 1000m, expenseAccount, transfer, bankAccount,
            null, null, null);

        Assert.AreEqual(180m, expense.TaxAmount);
        Assert.AreEqual(1180m, expense.Total);
        Assert.AreEqual(expenseAccount.Id, expense.ExpenseAccountId);
        Assert.AreEqual(bankAccount.Id, expense.PaymentAccountId);
        Assert.AreEqual("Asesoría Uno", expense.SupplierName);
    }

    [TestMethod]
    public void Expense_rejects_supplier_document_without_supplier()
    {
        var tenantId = Guid.NewGuid();
        var expenseAccount = new ChartAccount(tenantId, "5100", "Servicios profesionales", AccountType.Expense);
        var bankAccount = new ChartAccount(tenantId, "1010", "Banco principal", AccountType.Asset);
        var transfer = new TenantPaymentMethod(tenantId, "transfer", "Transferencia", PaymentMethodType.Transfer,
            ledgerAccountId: bankAccount.Id);

        var rejected = false;
        try
        {
            _ = new Expense(tenantId, "G-20261202-00001", Guid.NewGuid(), Guid.NewGuid(),
                new DateOnly(2026, 12, 2), "Servicio de contabilidad", null, null, "FAC-82",
                null, 0m, 1000m, expenseAccount, transfer, bankAccount, null, null, null);
        }
        catch (DomainException) { rejected = true; }
        Assert.IsTrue(rejected);
    }
}
