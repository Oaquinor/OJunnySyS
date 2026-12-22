using System.Globalization;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;

namespace OJunnySyS.Web.Presentation;

public static class AnnualClosingCsvWriter
{
    public static bool SameLedger(AnnualLedger a, AnnualLedger b) =>
        a.Year == b.Year && a.Today == b.Today && a.Currency == b.Currency && a.CompanyName == b.CompanyName &&
        a.JournalDebit == b.JournalDebit && a.JournalCredit == b.JournalCredit &&
        a.ClosedMonths.Order().SequenceEqual(b.ClosedMonths.Order()) &&
        a.Accounts.OrderBy(x => x.Id).SequenceEqual(b.Accounts.OrderBy(x => x.Id));

    public static string Write(AnnualLedger ledger, AnnualClosing proposal, ClosingBalance? destination)
    {
        var rows = new List<string> { "Sección,Concepto,Cuenta,Ejercicio,Moneda,Cargo,Abono,Importe" };
        void Add(string section, string concept, string code = "", decimal? debit = null, decimal? credit = null, decimal? amount = null) =>
            rows.Add(string.Join(',', Text(section), Text(concept), Text(code), ledger.Year.ToString(CultureInfo.InvariantCulture),
                Text(ledger.Currency), Number(debit), Number(credit), Number(amount)));
        Add("Control", "PROPUESTA NO CONTABILIZADA");
        Add("Control", ledger.CompanyName);
        Add("Control", "Revisión: " + ledger.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add("Control", proposal.Blocks.Count > 0 ? "Con bloqueos" : "Sin bloqueos detectados");
        if (destination is not null) Add("Cuenta seleccionada", destination.Name, destination.Code);
        foreach (var blocker in proposal.Blocks) Add("Bloqueo", blocker);
        if (proposal.OpenMonths.Count > 0)
            Add("Control", "Meses abiertos: " + string.Join(", ", proposal.OpenMonths));
        Add("Resultado", "Ingresos netos", amount: proposal.Revenue);
        Add("Resultado", "Gastos netos", amount: proposal.Expenses);
        Add("Resultado", "Resultado del ejercicio", amount: proposal.Result);
        foreach (var line in proposal.Rows)
            Add("Línea", line.Account.Name, line.Account.Code, line.Debit, line.Credit);
        Add("Totales", "Propuesta", debit: proposal.Debit, credit: proposal.Credit, amount: proposal.Debit - proposal.Credit);
        Add("Conciliación", "Mayor", debit: proposal.LedgerDebit, credit: proposal.LedgerCredit);
        Add("Conciliación", "Diario", debit: ledger.JournalDebit, credit: ledger.JournalCredit);
        Add("Conciliación", "Diferencia", debit: proposal.LedgerDebit - ledger.JournalDebit, credit: proposal.LedgerCredit - ledger.JournalCredit);
        return "\uFEFF" + string.Join("\r\n", rows);
    }

    private static string Number(decimal? amount) => amount?.ToString("0.00", CultureInfo.InvariantCulture) ?? "";
    private static string Text(string value) =>
        CsvText.Escape(value.TrimStart() is { Length: > 0 } t && t[0] is '=' or '+' or '-' or '@'
            ? t : value);
}
