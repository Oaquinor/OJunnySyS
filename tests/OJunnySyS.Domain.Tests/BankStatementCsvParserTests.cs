using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class BankStatementCsvParserTests
{
    [TestMethod]
    public void ReadTable_HandlesSemicolonDelimitedQuotedFieldsAndEscapedQuotes()
    {
        var table = BankStatementCsvParser.ReadTable("Fecha;Descripción;Importe;Ref\r\n27/11/2026;\"Pago; proveedor\";-1.234,56;\"AB\"\"1\"");

        Assert.AreEqual(';', table.Delimiter);
        Assert.AreEqual(4, table.Headers.Count);
        Assert.AreEqual("Pago; proveedor", table.Rows[0][1]);
        Assert.AreEqual("AB\"1", table.Rows[0][3]);
    }

    [TestMethod]
    public void MapLines_UsesExplicitDateAndNumberFormatsAndReportsInvalidRows()
    {
        var table = BankStatementCsvParser.ReadTable("Date,Description,Amount,Reference\n2026-11-27,Deposit,1250.50,A-1\nbad,Fee,-10.00,B-2");
        var result = BankStatementCsvParser.MapLines(table, new BankCsvMapping(0, 1, 2, 3,
            BankCsvDateFormat.YearMonthDay, BankCsvNumberFormat.DecimalPoint));

        Assert.AreEqual(1, result.Lines.Count);
        Assert.AreEqual(new DateOnly(2026, 11, 27), result.Lines[0].TransactionDate);
        Assert.AreEqual(1250.50m, result.Lines[0].Amount);
        Assert.AreEqual("A-1", result.Lines[0].Reference);
        Assert.AreEqual(1, result.Errors.Count);
        StringAssert.Contains(result.Errors[0], "Fila 3");
    }

    [TestMethod]
    public void MapLines_CombinesSeparateDebitAndCreditColumnsIntoSignedMovements()
    {
        var table = BankStatementCsvParser.ReadTable("Fecha;Descripción;Débito;Crédito;Referencia\n27/11/2026;Depósito;;1.250,50;D-1\n28/11/2026;Comisión;25,25;;F-2\n29/11/2026;Ambiguo;10,00;20,00;A-3");

        var result = BankStatementCsvParser.MapLines(table, new BankCsvMapping(0, 1, 2, 4,
            BankCsvDateFormat.DayMonthYear, BankCsvNumberFormat.DecimalComma, 2, 3));

        Assert.AreEqual(2, result.Lines.Count);
        Assert.AreEqual(1250.50m, result.Lines[0].Amount);
        Assert.AreEqual(-25.25m, result.Lines[1].Amount);
        Assert.AreEqual("F-2", result.Lines[1].Reference);
        Assert.AreEqual(1, result.Errors.Count);
        StringAssert.Contains(result.Errors[0], "ambiguo");
    }

    [TestMethod]
    public void MapLines_RejectsAmbiguousOrIncompleteDebitCreditMappings()
    {
        var table = BankStatementCsvParser.ReadTable("Date,Description,Debit,Credit\n2026-11-27,Transfer,10,20");
        var mapping = new BankCsvMapping(0, 1, 2, null,
            BankCsvDateFormat.YearMonthDay, BankCsvNumberFormat.DecimalPoint, 2, 3);

        var result = BankStatementCsvParser.MapLines(table, mapping);

        Assert.AreEqual(0, result.Lines.Count);
        Assert.AreEqual(1, result.Errors.Count);
        StringAssert.Contains(result.Errors[0], "ambiguo");
        Assert.Throws<DomainException>(() => BankStatementCsvParser.MapLines(table, mapping with { CreditColumn = null }));
    }

    [TestMethod]
    public void SuggestMapping_RecognizesAccentedHeadersAndDominicanSplitAmountFormats()
    {
        var table = BankStatementCsvParser.ReadTable("Fecha de transacción;Descripción;Débito RD$;Crédito RD$;No. Referencia\n27/11/2026;Pago a proveedor;15,00;;OP-8");

        var mapping = BankStatementCsvParser.SuggestMapping(table);

        Assert.AreEqual(0, mapping.DateColumn);
        Assert.AreEqual(1, mapping.DescriptionColumn);
        Assert.AreEqual(2, mapping.DebitColumn);
        Assert.AreEqual(3, mapping.CreditColumn);
        Assert.AreEqual(4, mapping.ReferenceColumn);
        Assert.AreEqual(BankCsvDateFormat.DayMonthYear, mapping.DateFormat);
        Assert.AreEqual(BankCsvNumberFormat.DecimalComma, mapping.NumberFormat);
    }

    [TestMethod]
    public void MapLines_AcceptsDateTimeStampInConfiguredCalendarFormat()
    {
        var table = BankStatementCsvParser.ReadTable("Date,Description,Amount\n2026-11-27 14:35:10,Deposit,10.00");

        var result = BankStatementCsvParser.MapLines(table, new BankCsvMapping(0, 1, 2, null,
            BankCsvDateFormat.YearMonthDay, BankCsvNumberFormat.DecimalPoint));

        Assert.AreEqual(new DateOnly(2026, 11, 27), result.Lines.Single().TransactionDate);
    }

    [TestMethod]
    public void ReadTable_RejectsUnclosedQuotedFieldsAndMissingRows()
    {
        Assert.Throws<DomainException>(() => BankStatementCsvParser.ReadTable("Fecha;Descripción;Importe\n01/10/2026;\"sin cerrar;10"));
        Assert.Throws<DomainException>(() => BankStatementCsvParser.ReadTable("Fecha;Descripción;Importe"));
    }
}
