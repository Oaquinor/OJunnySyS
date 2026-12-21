using System.Globalization;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Banking;
namespace OJunnySyS.Web.Presentation;

public static class BankReconciliationCsvWriter
{
    public static string Write(BankReconciliationDto statement)
    {
        var rows = new List<string> { "Sección,Concepto,Fecha,Referencia,Asiento,Estado,Moneda,Importe" };
        void Row(string section, string concept, string date = "", string? reference = null,
            string? entry = null, string state = "", decimal? amount = null) =>
            rows.Add(string.Join(',', new[] { section, concept, date, reference, entry, state, statement.BankAccountCurrency }
                .Select(Text).Append(amount?.ToString("0.00", CultureInfo.InvariantCulture) ?? "")));

        Row("Resumen", statement.BankAccountName, Day(statement.PeriodEnd), statement.StatementNumber, statement.LedgerAccountCode,
            statement.Status == BankReconciliationStatus.Reconciled ? "Conciliado" : "Abierto");
        Row("Resumen", "Inicio del período", Day(statement.PeriodStart));
        Row("Resumen", "Balance inicial del estado", amount: statement.OpeningBalance);
        Row("Resumen", "Balance final del estado", amount: statement.ClosingBalance);
        Row("Resumen", "Pendiente neto en libros", amount: statement.OutstandingBookBalance);
        Row("Resumen", "Balance ajustado del estado", amount: statement.AdjustedStatementBalance);
        Row("Resumen", "Saldo en libros", amount: statement.BookBalance);
        Row("Resumen", "Diferencia (libros menos ajustado)", amount: statement.Difference);
        var matched = statement.MatchedBookMovements.ToDictionary(x => x.JournalEntryLineId);
        foreach (var line in statement.Lines)
        {
            var entry = line.JournalEntryLineId is { } id && matched.TryGetValue(id, out var movement)
                ? movement.EntryNumber : null;
            Row("Estado bancario", line.Description, Day(line.TransactionDate), line.Reference,
                entry, line.JournalEntryLineId.HasValue ? "Conciliado" : "Pendiente", line.Amount);
        }
        foreach (var movement in statement.UnmatchedBookMovements)
            Row("Pendiente en libros", movement.Description, Day(movement.TransactionDate),
                movement.Memo, movement.EntryNumber, "Pendiente", movement.Amount);

        return "\uFEFF" + string.Join("\r\n", rows);
    }

    // A user-entered reference or description must remain text even when a spreadsheet trims spaces.
    private static string Text(string? value)
    {
        var trimmed = value?.TrimStart();
        if (trimmed is { Length: > 0 } && trimmed[0] is '=' or '+' or '-' or '@' && value![0] != trimmed[0])
            value = "'" + value;
        return CsvText.Escape(value);
    }
    private static string Day(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
