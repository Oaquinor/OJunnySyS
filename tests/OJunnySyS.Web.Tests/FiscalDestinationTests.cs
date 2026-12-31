using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Infrastructure.Fiscal;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class FiscalDestinationTests
{
    // This is only the representation parser's input. No certificate, private key or valid signature.
    private const string Sample = """
        <ECF><Encabezado>
          <IdDoc><eNCF>E320000000000</eNCF></IdDoc>
          <Emisor><RNCEmisor>000000000</RNCEmisor><RazonSocialEmisor>Prueba local</RazonSocialEmisor>
            <DireccionEmisor>Sin valor fiscal</DireccionEmisor><Municipio>010100</Municipio><Provincia>010000</Provincia>
            <FechaEmision>01-01-2026</FechaEmision></Emisor>
          <Totales><MontoTotal>30.00</MontoTotal></Totales>
        </Encabezado>
        <DetallesItems><Item><NombreItem>Ensayo</NombreItem><CantidadItem>1</CantidadItem>
          <PrecioUnitarioItem>30.00</PrecioUnitarioItem><MontoItem>30.00</MontoItem></Item></DetallesItems>
        <FechaHoraFirma>01-01-2026 10:00:01</FechaHoraFirma><SignatureValue>QA-INVALID</SignatureValue></ECF>
        """;
    private static IDgiiElectronicFiscalRepresentationBuilder Builder() =>
        new DgiiElectronicFiscalRepresentationBuilder(new DgiiElectronicFiscalLocationCatalog());

    [TestMethod]
    [DataRow("test", "testecf")]
    [DataRow("certification", "certecf")]
    [DataRow("production", "ecf")]
    public void VerificationAndQrUseTheRecordedEnvironment(string environment, string prefix)
    {
        var builder = Builder();
        foreach (var summary in new[] { false, true })
        {
            var value = builder.Build(Sample, "32", summary, environment);
            var uri = new Uri(value.QueryUrl);
            Assert.AreEqual("https", uri.Scheme);
            Assert.AreEqual(summary ? "fc.dgii.gov.do" : "ecf.dgii.gov.do", uri.Host);
            Assert.AreEqual("/" + prefix + (summary ? "/consultatimbrefc" : "/consultatimbre"), uri.AbsolutePath.ToLowerInvariant());
            StringAssert.Contains(uri.Query, "ENCF=E320000000000");
            StringAssert.Contains(uri.Query, "MontoTotal=30.00");
            StringAssert.StartsWith(value.QrCodeDataUri, "data:image/svg+xml;base64,");
            Assert.AreNotEqual(builder.Build(Sample, "32", summary, environment == "test" ? "certification" : "test").QrCodeDataUri, value.QrCodeDataUri);
        }
    }

    [TestMethod]
    public void InvalidEnvironmentDoesNotFallBackToProduction()
    {
        Assert.Throws<DomainException>(() => Builder().Build(Sample, "32", false, "undefined"));
    }
}
