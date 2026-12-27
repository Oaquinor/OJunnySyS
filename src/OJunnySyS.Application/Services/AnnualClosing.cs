using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed record ClosingRow(ClosingBalance Account, decimal Debit, decimal Credit);
public sealed record AnnualClosing(IReadOnlyList<ClosingRow> Rows, decimal Revenue, decimal Expenses,
    decimal LedgerDebit, decimal LedgerCredit, IReadOnlyList<int> OpenMonths, IReadOnlyList<string> Blocks)
{
    public decimal Result => Revenue - Expenses;
    public decimal Debit => Rows.Sum(x => x.Debit);
    public decimal Credit => Rows.Sum(x => x.Credit);

    public static bool IsDestination(ClosingBalance account) =>
        account.Type == AccountType.Equity && account.Active &&
        account.Name.Trim().ToLowerInvariant() is "resultados acumulados" or "utilidades retenidas"
            or "beneficios acumulados" or "utilidades acumuladas" or "ganancias retenidas";

    public static AnnualClosing Preview(AnnualLedger ledger, Guid? destination)
    {
        var accounts = ledger.Accounts;
        var equity = accounts.SingleOrDefault(x => x.Id == destination && IsDestination(x));
        if (destination.HasValue && equity == null)
            throw new DomainException("Elige una cuenta activa de resultados acumulados de esta empresa.");
        var nominal = accounts.Where(x => x.Type is AccountType.Revenue or AccountType.Expense)
            .Where(x => x.Debit != x.Credit).OrderBy(x => x.Code).ToArray();
        var revenue = nominal.Where(x => x.Type == AccountType.Revenue).Sum(x => x.Credit - x.Debit);
        var expenses = nominal.Where(x => x.Type == AccountType.Expense).Sum(x => x.Debit - x.Credit);
        var result = revenue - expenses;
        var rows = nominal.Select(x => new ClosingRow(x, Math.Max(x.Credit - x.Debit, 0m),
            Math.Max(x.Debit - x.Credit, 0m))).ToList();
        if (equity != null && result != 0)
            rows.Add(new(equity, Math.Max(-result, 0m), Math.Max(result, 0m)));
        var open = Enumerable.Range(1, 12).Except(ledger.ClosedMonths).ToArray();
        var debit = accounts.Sum(x => x.Debit);
        var credit = accounts.Sum(x => x.Credit);
        var blocks = new List<string>();
        if (ledger.Year >= ledger.Today.Year) blocks.Add("El ejercicio todavía no ha terminado.");
        if (open.Length > 0) blocks.Add($"Hay {open.Length} meses abiertos.");
        if (nominal.Length == 0) blocks.Add("No hay saldos nominales pendientes de cierre.");
        if (nominal.Any(x => !x.Active)) blocks.Add("Hay cuentas nominales inactivas con saldo.");
        if (debit != credit || debit != ledger.JournalDebit || credit != ledger.JournalCredit)
            blocks.Add("Los movimientos del mayor no concuerdan con el diario.");
        if (result != 0 && equity == null)
            blocks.Add(accounts.Any(IsDestination) ? "Selecciona la cuenta de resultados acumulados."
                : "Falta una cuenta activa de patrimonio llamada Resultados acumulados.");
        if (rows.Count > 200) blocks.Add("El asiento supera el límite de 200 líneas.");
        return new(rows, revenue, expenses, debit, credit, open, blocks);
    }
}
