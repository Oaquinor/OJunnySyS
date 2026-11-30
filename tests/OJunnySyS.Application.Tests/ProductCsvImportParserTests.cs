using OJunnySyS.Application.Services;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class ProductCsvImportParserTests
{
    [TestMethod]
    public void Parse_SupportsSemicolonDecimalCommaAndQuotedNames()
    {
        const string csv = "SKU;Nombre;Grupo;Subgrupo;Precio;Código de barras;Impuesto %\r\nCAF-001;\"Café, molido\";Bebidas;Café;12,50;746000000001;18";

        var (rows, issues) = ProductCsvImportParser.Parse(csv);

        Assert.AreEqual(1, rows.Count);
        Assert.AreEqual(0, issues.Count);
        Assert.AreEqual("Café, molido", rows[0].Name);
        Assert.AreEqual(12.50m, rows[0].UnitPrice);
        Assert.AreEqual(.18m, rows[0].TaxRateOverride);
    }

    [TestMethod]
    public void Parse_ReadsOptionalVariantFamilyAndAttributes()
    {
        const string csv = "SKU,Nombre,Precio,Familia,Variante\nTSHIRT-BLU-M,Camiseta,850.00,Camiseta deportiva,Azul · Talla M";

        var (rows, issues) = ProductCsvImportParser.Parse(csv);

        Assert.AreEqual(0, issues.Count);
        Assert.AreEqual("Camiseta deportiva", rows.Single().VariantFamily);
        Assert.AreEqual("Azul · Talla M", rows.Single().VariantLabel);
    }

    [TestMethod]
    public void Parse_ReportsBadAmountsWithSourceLine()
    {
        const string csv = "SKU,Nombre,Precio\nSKU-1,Café,no-es-precio";

        var (_, issues) = ProductCsvImportParser.Parse(csv);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(2, issues[0].SourceLine);
        StringAssert.Contains(issues[0].Message, "precio");
    }

    [TestMethod]
    public void Parse_RejectsUnclosedQuotes()
    {
        const string csv = "SKU,Nombre,Precio\nSKU-1,\"Café,250";

        Assert.Throws<InvalidOperationException>(() => ProductCsvImportParser.Parse(csv));
    }
}
