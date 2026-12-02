using OJunnySyS.Domain.Common;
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
}
