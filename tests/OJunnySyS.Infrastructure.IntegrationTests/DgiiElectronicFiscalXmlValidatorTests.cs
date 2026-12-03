using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Infrastructure.Fiscal;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class DgiiElectronicFiscalXmlValidatorTests
{
    [TestMethod]
    public void Loads_each_current_DGII_schema_and_rejects_an_incomplete_document()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        foreach (var type in new[] { "31", "32", "33", "34", "41", "43", "44", "45", "46", "47", "RFCE32" })
            Assert.Throws<DomainException>(() => validator.ValidateElectronicFiscalXml(type, "<ECF/>"), $"Expected {type} validation to reject an incomplete document.");
    }

    [TestMethod]
    public void Rejects_DTD_and_external_entity_payloads()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        const string xml = "<!DOCTYPE ECF [<!ENTITY x SYSTEM 'file:///C:/Windows/win.ini'>]><ECF>&x;</ECF>";
        Assert.Throws<DomainException>(() => validator.ValidateElectronicFiscalXml("31", xml));
    }

    [TestMethod]
    public void Builds_and_validates_a_consumer_eCF_from_fiscal_sale_snapshots()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", "8095550101",
            "facturacion@example.com", null, "Consumidor final", null, null, "E320000000001",
            new DateTimeOffset(2026, 12, 3, 14, 30, 0, TimeSpan.FromHours(-4)),
            new DateTimeOffset(2026, 12, 3, 14, 30, 1, TimeSpan.FromHours(-4)), "01", "1",
            [new("1", 118m)],
            [new("SKU-1", "Producto de prueba", 1, 100m, 0m, 100m, 18m, DgiiTaxIndicator.Itbis18Percent, 0.18m)]);

        var xml = builder.Build(draft);

        StringAssert.Contains(xml, "<TipoeCF>32</TipoeCF>");
        StringAssert.Contains(xml, "<IndicadorFacturacion>1</IndicadorFacturacion>");
        StringAssert.Contains(xml, "<MontoTotal>118.00</MontoTotal>");
    }

    [TestMethod]
    public void Rejects_consumer_eCF_lines_without_tax_classification()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", null,
            null, null, null, null, null, "E320000000001", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, "01", "1",
            [new("1", 118m)],
            [new("SKU-1", "Producto de prueba", 1, 100m, 0m, 100m, 18m, null, 0.18m)]);

        Assert.Throws<DomainException>(() => builder.Build(draft));
    }

    [TestMethod]
    public void Requires_buyer_identity_for_consumer_eCF_of_250000_or_more()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", null,
            null, null, null, null, null, "E320000000001", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
            "01", "2", [],
            [new("SKU-1", "Producto de prueba", 1, 250_000m, 0m, 250_000m, 0m, DgiiTaxIndicator.Exempt, 0m)]);

        Assert.Throws<DomainException>(() => builder.Build(draft));
    }
}
