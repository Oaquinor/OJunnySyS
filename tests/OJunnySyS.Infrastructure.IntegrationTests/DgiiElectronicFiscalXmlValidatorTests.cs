using OJunnySyS.Domain.Common;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Fiscal;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Options;
using OJunnySyS.Infrastructure.Fiscal;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class DgiiElectronicFiscalXmlValidatorTests
{
    [TestMethod]
    public void Loads_each_current_DGII_schema_and_rejects_an_incomplete_document()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        foreach (var type in new[] { "31", "32", "33", "34", "41", "43", "44", "45", "46", "47", "RFCE32", "ARECF", "ACECF" })
            Assert.Throws<DomainException>(() => validator.ValidateElectronicFiscalXml(type, "<ECF/>"), $"Expected {type} validation to reject an incomplete document.");
    }

    [TestMethod]
    public void Validates_the_official_ARECF_shape_and_rejects_unknown_receipt_statuses()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        const string validReceipt = "<ARECF><DetalleAcusedeRecibo><Version>1.0</Version><RNCEmisor>101010101</RNCEmisor><RNCComprador>131123456</RNCComprador><eNCF>E310000000001</eNCF><Estado>0</Estado><FechaHoraAcuseRecibo>01-01-2026 12:00:00</FechaHoraAcuseRecibo></DetalleAcusedeRecibo></ARECF>";

        validator.ValidateElectronicFiscalXml("ARECF", validReceipt, allowUnsignedDocument: true);
        Assert.Throws<DomainException>(() => validator.ValidateElectronicFiscalXml("ARECF",
            validReceipt.Replace("<Estado>0</Estado>", "<Estado>2</Estado>", StringComparison.Ordinal), allowUnsignedDocument: true));
    }

    [TestMethod]
    public void Builds_and_signs_ARECF_for_received_and_rejected_documents()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=ARECF integration test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2));
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiElectronicFiscalAcknowledgementBuilder(validator);
        var gateway = new DgiiElectronicInvoicingGateway(new HttpClient(), validator);
        var acknowledgedAt = new DateTimeOffset(2026, 12, 6, 14, 30, 0, TimeSpan.FromHours(-4));
        var receivedXml = builder.Build(new("101010101", "131123456", "E310000000001", true, acknowledgedAt));
        var rejectedXml = builder.Build(new("101010101", "131123456", "E310000000001", false, acknowledgedAt, 2));

        var signedReceivedXml = gateway.SignXml("ARECF", receivedXml, certificate);
        var signedRejectedXml = gateway.SignXml("ARECF", rejectedXml, certificate);

        validator.ValidateElectronicFiscalXml("ARECF", signedReceivedXml);
        validator.ValidateElectronicFiscalXml("ARECF", signedRejectedXml);
        StringAssert.Contains(signedReceivedXml, "<Estado>0</Estado>");
        StringAssert.Contains(signedReceivedXml, "06-12-2026 14:30:00");
        StringAssert.Contains(signedRejectedXml, "<Estado>1</Estado>");
        StringAssert.Contains(signedRejectedXml, "<CodigoMotivoNoRecibido>2</CodigoMotivoNoRecibido>");
    }

    [TestMethod]
    public void Requires_a_valid_reason_when_generating_a_nonreceipt_acknowledgement()
    {
        var builder = new DgiiElectronicFiscalAcknowledgementBuilder(new DgiiElectronicFiscalXmlValidator());

        Assert.Throws<DomainException>(() => builder.Build(new("101010101", "131123456", "E310000000001",
            false, DateTimeOffset.UtcNow)));
        Assert.Throws<DomainException>(() => builder.Build(new("101010101", "131123456", "E310000000001",
            true, DateTimeOffset.UtcNow, 1)));
    }

    [TestMethod]
    public void Parses_signed_ECF_and_ACECF_routing_metadata_only_after_XSD_validation()
    {
        using var rootKey = RSA.Create(2048);
        var rootRequest = new CertificateRequest("CN=DGII Test Root", rootKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        rootRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        rootRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(rootRequest.PublicKey, false));
        using var rootCertificate = rootRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(20));
        using var signerKey = RSA.Create(2048);
        var signerRequest = new CertificateRequest("CN=Inbound fiscal document test, SERIALNUMBER=101010101", signerKey,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        signerRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        signerRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        using var publicSigner = signerRequest.Create(rootCertificate, DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow.AddDays(2), RandomNumberGenerator.GetBytes(16));
        using var certificate = publicSigner.CopyWithPrivateKey(signerKey);
        var validator = new DgiiElectronicFiscalXmlValidator();
        var gateway = new DgiiElectronicInvoicingGateway(new HttpClient(), validator);
        using var signatureVerifier = new DgiiIncomingFiscalSignatureVerifier(Options.Create(new DgiiIncomingSignatureOptions
        {
            TrustedRootCertificatesPem = [rootCertificate.ExportCertificatePem()],
            CheckRevocationOnline = false
        }));
        var parser = new DgiiIncomingFiscalDocumentParser(validator, signatureVerifier);
        using var unconfiguredVerifier = new DgiiIncomingFiscalSignatureVerifier(Options.Create(new DgiiIncomingSignatureOptions()));
        Assert.Throws<DomainException>(() => unconfiguredVerifier.Verify("<ECF/>", "101010101"));
        var issuedAt = new DateTimeOffset(2026, 12, 6, 14, 30, 0, TimeSpan.FromHours(-4));
        var invoiceBuilder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", null,
            "facturacion@example.com", "131123456", "Cliente Demo SRL", null, "Calle Cliente 42", "E310000000001",
            issuedAt, issuedAt.AddSeconds(1), "01", "2", [],
            [new("SKU-1", "Producto de prueba", 1, 100m, 0m, 100m, 18m, DgiiTaxIndicator.Itbis18Percent, 0.18m)],
            DocumentType: "31", SequenceExpiresAt: new DateOnly(2027, 12, 31),
            IssuerMunicipality: "010100", IssuerProvince: "010000");
        var signedEcf = gateway.SignXml("31", invoiceBuilder.Build(draft), certificate);
        Assert.Throws<DomainException>(() => signatureVerifier.Verify(signedEcf, "131123456"));
        const string approval = "<ACECF><DetalleAprobacionComercial><Version>1.0</Version><RNCEmisor>101010101</RNCEmisor><eNCF>E310000000001</eNCF><FechaEmision>01-01-2026</FechaEmision><MontoTotal>100.00</MontoTotal><RNCComprador>131123456</RNCComprador><Estado>2</Estado><DetalleMotivoRechazo>Prueba</DetalleMotivoRechazo><FechaHoraAprobacionComercial>01-01-2026 12:00:00</FechaHoraAprobacionComercial></DetalleAprobacionComercial></ACECF>";
        using var buyerKey = RSA.Create(2048);
        var buyerRequest = new CertificateRequest("CN=Buyer test signer, SERIALNUMBER=131123456", buyerKey,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        buyerRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        buyerRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        using var buyerPublicCertificate = buyerRequest.Create(rootCertificate, DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow.AddDays(2), RandomNumberGenerator.GetBytes(16));
        using var buyerCertificate = buyerPublicCertificate.CopyWithPrivateKey(buyerKey);
        var signedApproval = gateway.SignXml("ACECF", approval, buyerCertificate);

        var incomingEcf = parser.Parse(signedEcf);
        var incomingApproval = parser.Parse(signedApproval);

        Assert.AreEqual("31", incomingEcf.DocumentType);
        Assert.AreEqual("101010101", incomingEcf.IssuerRnc);
        Assert.AreEqual("131123456", incomingEcf.BuyerRnc);
        Assert.AreEqual("E310000000001", incomingEcf.ElectronicNcf);
        Assert.AreEqual("ACECF", incomingApproval.DocumentType);
        Assert.AreEqual(2, incomingApproval.CommercialState);
        var consumerInvoice = draft with { DocumentType = "32", ENcf = "E320000000002" };
        var signedConsumerInvoice = gateway.SignXml("32", invoiceBuilder.Build(consumerInvoice), certificate);
        Assert.Throws<DomainException>(() => parser.Parse(signedConsumerInvoice));
        Assert.Throws<DomainException>(() => parser.Parse(approval));
        var tamperedApproval = signedApproval.Replace("<Estado>2</Estado>", "<Estado>1</Estado>", StringComparison.Ordinal);
        Assert.AreNotEqual(signedApproval, tamperedApproval);
        Assert.Throws<DomainException>(() => parser.Parse(tamperedApproval));
    }

    [TestMethod]
    public void Validates_ACECF_format_and_rejects_an_unsupported_commercial_state()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        const string validApproval = """
            <ACECF><DetalleAprobacionComercial><Version>1.0</Version><RNCEmisor>101010101</RNCEmisor><eNCF>E310000000001</eNCF><FechaEmision>01-01-2026</FechaEmision><MontoTotal>100.00</MontoTotal><RNCComprador>131123456</RNCComprador><Estado>1</Estado><FechaHoraAprobacionComercial>01-01-2026 12:00:00</FechaHoraAprobacionComercial></DetalleAprobacionComercial></ACECF>
            """;

        validator.ValidateElectronicFiscalXml("ACECF", validApproval, allowUnsignedDocument: true);
        Assert.Throws<DomainException>(() => validator.ValidateElectronicFiscalXml("ACECF",
            validApproval.Replace("<Estado>1</Estado>", "<Estado>3</Estado>", StringComparison.Ordinal), allowUnsignedDocument: true));
    }

    [TestMethod]
    public void Rejects_DTD_and_external_entity_payloads()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        const string xml = "<!DOCTYPE ECF [<!ENTITY x SYSTEM 'file:///C:/Windows/win.ini'>]><ECF>&x;</ECF>";
        Assert.Throws<DomainException>(() => validator.ValidateElectronicFiscalXml("31", xml));
    }

    [TestMethod]
    public void Loads_DGII_province_and_municipality_codes_from_the_embedded_official_schema()
    {
        var catalog = new DgiiElectronicFiscalLocationCatalog();

        Assert.IsTrue(catalog.GetProvinces().Any(x => x.Code == "010000" && x.Name == "DISTRITO NACIONAL"));
        Assert.IsTrue(catalog.GetMunicipalities("010000").Any(x => x.Code == "010100" && x.Name == "MUNICIPIO SANTO DOMINGO DE GUZMÁN"));
        Assert.IsTrue(catalog.IsValid("010000", "010100"));
        Assert.IsFalse(catalog.IsValid("020000", "010100"));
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
            [new("SKU-1", "Producto de prueba", 1, 100m, 0m, 100m, 18m, DgiiTaxIndicator.Itbis18Percent, 0.18m)],
            IssuerMunicipality: "010100", IssuerProvince: "010000");

        var xml = builder.Build(draft);

        StringAssert.Contains(xml, "<TipoeCF>32</TipoeCF>");
        StringAssert.Contains(xml, "<IndicadorFacturacion>1</IndicadorFacturacion>");
        StringAssert.Contains(xml, "<MontoTotal>118.00</MontoTotal>");
    }

    [TestMethod]
    public void Builds_and_validates_E31_with_buyer_identity_and_authorized_sequence_expiration()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var issuedAt = new DateTimeOffset(2026, 12, 3, 14, 30, 0, TimeSpan.FromHours(-4));
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", null,
            "facturacion@example.com", "131880681", "Cliente Empresa SRL", null, "Calle Cliente 42", "E310000000001",
            issuedAt, issuedAt, "01", "2", [],
            [new("SKU-1", "Producto de prueba", 1, 100m, 0m, 100m, 18m, DgiiTaxIndicator.Itbis18Percent, 0.18m)],
            "31", new DateOnly(2027, 12, 31), new DateOnly(2027, 1, 2), "010100", "010000");

        var xml = builder.Build(draft);

        validator.ValidateElectronicFiscalXml("31", xml, allowUnsignedDocument: true);
        StringAssert.Contains(xml, "<TipoeCF>31</TipoeCF>");
        StringAssert.Contains(xml, "<eNCF>E310000000001</eNCF>");
        StringAssert.Contains(xml, "<FechaVencimientoSecuencia>31-12-2027</FechaVencimientoSecuencia>");
        StringAssert.Contains(xml, "<FechaLimitePago>02-01-2027</FechaLimitePago>");
        StringAssert.Contains(xml, "<RNCComprador>131880681</RNCComprador>");
        StringAssert.Contains(xml, "<RazonSocialComprador>Cliente Empresa SRL</RazonSocialComprador>");

        using var rsa = RSA.Create(2048);
        var certificateRequest = new CertificateRequest("CN=e-CF31 representation test", rsa, HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        using var certificate = certificateRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2));
        var signedXml = new DgiiElectronicInvoicingGateway(new HttpClient(), validator).SignXml("31", xml, certificate);
        var representation = new DgiiElectronicFiscalRepresentationBuilder(new DgiiElectronicFiscalLocationCatalog()).Build(signedXml, "31", isConsumerSummary: false);
        Assert.AreEqual("Factura de Crédito Fiscal Electrónica", representation.DocumentTitle);
        Assert.AreEqual("Comercio Demo SRL", representation.IssuerName);
        Assert.AreEqual("101010101", representation.IssuerRnc);
        Assert.AreEqual("Av. Principal 123", representation.IssuerAddress);
        Assert.AreEqual("MUNICIPIO SANTO DOMINGO DE GUZMÁN", representation.IssuerMunicipalityName);
        Assert.AreEqual("DISTRITO NACIONAL", representation.IssuerProvinceName);
        Assert.AreEqual("Cliente Empresa SRL", representation.BuyerName);
        Assert.AreEqual("Calle Cliente 42", representation.BuyerAddress);
        Assert.AreEqual(new DateOnly(2027, 12, 31), representation.SequenceExpirationDate);
        Assert.AreEqual(100m, representation.TaxableSubtotal);
        Assert.AreEqual(0m, representation.ExemptSubtotal);
        Assert.AreEqual(18m, representation.TotalTax);
        Assert.AreEqual(118m, representation.Total);
        Assert.AreEqual(1, representation.Lines.Count);
        Assert.AreEqual("Producto de prueba", representation.Lines[0].Description);
        Assert.AreEqual(18m, representation.Lines[0].Tax);
        Assert.AreEqual(100m, representation.Lines[0].Value);
        StringAssert.StartsWith(representation.QueryUrl, "https://ecf.dgii.gov.do/ecf/ConsultaTimbre?");
        StringAssert.Contains(representation.QueryUrl, "RncComprador=131880681");
    }

    [TestMethod]
    public void Rejects_E31_without_buyer_identity_or_sequence_expiration()
    {
        var builder = new DgiiConsumerInvoiceXmlBuilder(new DgiiElectronicFiscalXmlValidator());
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", null,
            null, null, null, null, null, "E310000000001", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
            "01", "2", [], [new("SKU-1", "Producto de prueba", 1, 100m, 0m, 100m, 18m,
                DgiiTaxIndicator.Itbis18Percent, 0.18m)], "31");

        Assert.Throws<DomainException>(() => builder.Build(draft));
    }

    [TestMethod]
    public void Rejects_consumer_eCF_lines_without_tax_classification()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", null,
            null, null, null, null, null, "E320000000001", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, "01", "1",
            [new("1", 118m)],
            [new("SKU-1", "Producto de prueba", 1, 100m, 0m, 100m, 18m, null, 0.18m)],
            IssuerMunicipality: "010100", IssuerProvince: "010000");

        Assert.Throws<DomainException>(() => builder.Build(draft));
    }

    [TestMethod]
    public void Builds_and_validates_electronic_credit_note_with_reference_and_time_indicator()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiElectronicCreditNoteXmlBuilder(validator);
        var invoiceDate = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.FromHours(-4));
        var draft = new DgiiElectronicCreditNoteDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", "8095550101",
            "facturacion@example.com", null, "Consumidor final", null, null, "E340000000001",
            new DateTimeOffset(2026, 12, 3, 14, 30, 0, TimeSpan.FromHours(-4)),
            new DateTimeOffset(2026, 12, 3, 14, 30, 1, TimeSpan.FromHours(-4)), "01", "1", "E320000000001",
            invoiceDate, 3, "Devolución parcial", [new("SKU-1", "Producto devuelto", 1, 100m, 0m, 100m, 18m,
                DgiiTaxIndicator.Itbis18Percent, 0.18m)], "010100", "010000");

        var line = draft.Lines.Single();
        var scaled = draft with { Lines = [line with { Quantity = 1.0000m }] };
        StringAssert.Contains(builder.Build(scaled), "<CantidadItem>1</CantidadItem>");
        var fraction = draft with { Lines = [line with { Quantity = 1.2500m, UnitPrice = 80m }] };
        StringAssert.Contains(builder.Build(fraction), "<CantidadItem>1.25</CantidadItem>");
        var tooPrecise = draft with { Lines = [line with { Quantity = 1.0010m, UnitPrice = 99.90m }] };
        var error = Assert.Throws<DomainException>(() => builder.Build(tooPrecise));
        StringAssert.Contains(error.Message, "No se redondeó");

        var xml = builder.Build(draft);

        StringAssert.Contains(xml, "<TipoeCF>34</TipoeCF>");
        StringAssert.Contains(xml, "<IndicadorNotaCredito>1</IndicadorNotaCredito>");
        StringAssert.Contains(xml, "<NCFModificado>E320000000001</NCFModificado>");
        StringAssert.Contains(xml, "<CodigoModificacion>3</CodigoModificacion>");
        StringAssert.Contains(xml, "<MontoTotal>118.00</MontoTotal>");

        using var rsa = RSA.Create(2048);
        var certificateRequest = new CertificateRequest("CN=e-CF34 representation test", rsa, HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        using var certificate = certificateRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2));
        var signedXml = new DgiiElectronicInvoicingGateway(new HttpClient(), validator).SignXml("34", xml, certificate);
        var representation = new DgiiElectronicFiscalRepresentationBuilder(new DgiiElectronicFiscalLocationCatalog()).Build(signedXml, "34", isConsumerSummary: false);
        Assert.AreEqual("E320000000001", representation.ModifiedENcf);
        Assert.AreEqual("Nota de Crédito Electrónica", representation.DocumentTitle);
        Assert.AreEqual("Corrige montos del comprobante modificado", representation.ModificationDescription);
        StringAssert.StartsWith(representation.QueryUrl, "https://ecf.dgii.gov.do/ecf/ConsultaTimbre?");
        StringAssert.StartsWith(representation.QrCodeDataUri, "data:image/svg+xml;base64,");
    }

    [TestMethod]
    public void Requires_buyer_identity_for_consumer_eCF_of_250000_or_more()
    {
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", null,
            null, null, null, null, null, "E320000000001", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
            "01", "2", [],
            [new("SKU-1", "Producto de prueba", 1, 250_000m, 0m, 250_000m, 0m, DgiiTaxIndicator.Exempt, 0m)],
            IssuerMunicipality: "010100", IssuerProvince: "010000");

        Assert.Throws<DomainException>(() => builder.Build(draft));
    }

    [TestMethod]
    public void Converts_signed_ECF32_to_XSD_valid_RFCE_and_signs_the_summary()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=RFCE conversion test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2));
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", null,
            null, null, "Consumidor final", null, null, "E320000000001", DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow, "01", "1", [new("1", 118m)],
            [new("SKU-1", "Producto de prueba", 1, 100m, 0m, 100m, 18m, DgiiTaxIndicator.Itbis18Percent, 0.18m)],
            IssuerMunicipality: "010100", IssuerProvince: "010000");
        var gateway = new DgiiElectronicInvoicingGateway(new HttpClient(), validator);
        var signedEcf = gateway.SignXml("32", builder.Build(draft), certificate);

        var summary = builder.BuildSummary(signedEcf);
        var signedSummary = gateway.SignXml("RFCE32", summary.Xml, certificate);

        Assert.AreEqual("E320000000001", summary.ENcf);
        var signatureValue = System.Xml.Linq.XDocument.Parse(signedEcf).Descendants()
            .First(element => element.Name.LocalName == "SignatureValue").Value;
        Assert.AreEqual(signatureValue[..6], summary.SecurityCode);
        StringAssert.Contains(signedSummary, "<RFCE>");
        validator.ValidateElectronicFiscalXml("RFCE32", signedSummary);

        var representationBuilder = new DgiiElectronicFiscalRepresentationBuilder(new DgiiElectronicFiscalLocationCatalog());
        var summaryRepresentation = representationBuilder.Build(signedEcf, "32", isConsumerSummary: true);
        StringAssert.StartsWith(summaryRepresentation.QueryUrl, "https://fc.dgii.gov.do/eCF/ConsultaTimbreFC?");
        StringAssert.Contains(summaryRepresentation.QueryUrl, "RNCEmisor=101010101");
        StringAssert.Contains(summaryRepresentation.QueryUrl, "ENCF=E320000000001");
        Assert.AreEqual(signatureValue[..6], summaryRepresentation.SecurityCode);
        StringAssert.StartsWith(summaryRepresentation.QrCodeDataUri, "data:image/svg+xml;base64,");

        var standardRepresentation = representationBuilder.Build(signedEcf, "32", isConsumerSummary: false);
        StringAssert.StartsWith(standardRepresentation.QueryUrl, "https://ecf.dgii.gov.do/ecf/ConsultaTimbre?");
        var signedDocument = System.Xml.Linq.XDocument.Parse(signedEcf);
        var sourceIssueDate = signedDocument.Descendants().First(x => x.Name.LocalName == "FechaEmision").Value;
        var sourceSignatureDate = signedDocument.Descendants().First(x => x.Name.LocalName == "FechaHoraFirma").Value;
        StringAssert.Contains(standardRepresentation.QueryUrl, $"FechaEmision={sourceIssueDate}");
        StringAssert.Contains(standardRepresentation.QueryUrl, $"FechaFirma={Uri.EscapeDataString(sourceSignatureDate)}");
    }
}
