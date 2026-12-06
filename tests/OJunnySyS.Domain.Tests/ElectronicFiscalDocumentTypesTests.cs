using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class ElectronicFiscalDocumentTypesTests
{
    [TestMethod]
    public void Catalog_contains_unique_supported_codes_with_clear_DGII_names()
    {
        var types = ElectronicFiscalDocumentTypes.All;

        Assert.AreEqual(10, types.Count);
        Assert.AreEqual(types.Count, types.Select(x => x.Code).Distinct(StringComparer.Ordinal).Count());
        Assert.IsTrue(types.All(x => ElectronicFiscalDocumentTypes.IsSupported(x.Code) && !string.IsNullOrWhiteSpace(x.Name)));
        Assert.AreEqual("Factura de Crédito Fiscal Electrónica", types.Single(x => x.Code == "31").Name);
        Assert.AreEqual("Comprobante para Pagos al Exterior Electrónico", types.Single(x => x.Code == "47").Name);
        Assert.IsFalse(ElectronicFiscalDocumentTypes.IsSupported("35"));
        Assert.IsFalse(ElectronicFiscalDocumentTypes.IsSupported(null));
    }
}
