using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Fiscal;
using OJunnySyS.Infrastructure.Persistence;
using Microsoft.Extensions.Options;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class DgiiIncomingFiscalReceptionTests
{
    [TestMethod]
    public async Task Receives_signed_eCF_and_returns_a_signed_ARECF_idempotently()
    {
        using var rootKey = RSA.Create(2048);
        var rootRequest = new CertificateRequest("CN=DGII Inbound Test Root", rootKey,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        rootRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        rootRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(rootRequest.PublicKey, false));
        using var root = rootRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(20));
        using var issuer = CreateSigner(root, "101010101");
        using var buyer = CreateSigner(root, "131123456");

        var validator = new DgiiElectronicFiscalXmlValidator();
        var gateway = new DgiiElectronicInvoicingGateway(new HttpClient(), validator);
        using var verifier = new DgiiIncomingFiscalSignatureVerifier(Options.Create(new DgiiIncomingSignatureOptions
        {
            TrustedRootCertificatesPem = [root.ExportCertificatePem()],
            CheckRevocationOnline = false
        }));
        var parser = new DgiiIncomingFiscalDocumentParser(validator, verifier);
        var issuedAt = new DateTimeOffset(2026, 12, 6, 14, 30, 0, TimeSpan.FromHours(-4));
        var invoice = new DgiiConsumerInvoiceDraft("101010101", "Comercio emisor", "Av. Principal 1", null,
            null, "131123456", "Empresa receptora", null, null, "E310000000001", issuedAt,
            issuedAt.AddSeconds(1), "01", "2", [],
            [new("SKU-1", "Servicio", 1, 100m, 0m, 100m, 18m, DgiiTaxIndicator.Itbis18Percent, 0.18m)],
            DocumentType: "31", SequenceExpiresAt: new DateOnly(2027, 12, 31),
            IssuerMunicipality: "010100", IssuerProvince: "010000");
        var signedInvoice = gateway.SignXml("31", new DgiiConsumerInvoiceXmlBuilder(validator).Build(invoice), issuer);

        var tenant = new Tenant("Empresa receptora", "empresa-receptora", "owner@example.com", "America/Santo_Domingo");
        tenant.UpdateReceiptSettings("Empresa receptora", "131123456", "", "", "", "", "", "Gracias",
            80, true, true, true, "classic", false, "modern", 12, 0, 0, true, true);
        var profile = new ElectronicFiscalProfile(tenant.Id, DgiiEnvironment.Test, "certificate", "password",
            buyer.Thumbprint, buyer.NotAfter.ToUniversalTime(), false);
        var repository = new InMemoryIncomingRepository(tenant, profile);
        var service = new DgiiIncomingFiscalReceptionService(parser, repository,
            new DgiiElectronicFiscalAcknowledgementBuilder(validator), gateway, new InboundTestSecretProtector(
                Convert.ToBase64String(buyer.Export(X509ContentType.Pfx, "test-password")), "test-password"));

        var first = await service.ReceiveAsync(signedInvoice, isCommercialApproval: false);
        Assert.IsFalse(first.IsDuplicate);
        Assert.IsNotNull(first.SignedAcknowledgementXml);
        validator.ValidateElectronicFiscalXml("ARECF", first.SignedAcknowledgementXml!);
        verifier.Verify(first.SignedAcknowledgementXml!, "131123456");
        Assert.AreEqual("E310000000001", repository.Stored!.ElectronicNcf);
        Assert.AreEqual(tenant.Id, repository.Stored.TenantId);

        var duplicate = await service.ReceiveAsync(signedInvoice, isCommercialApproval: false);
        Assert.IsTrue(duplicate.IsDuplicate);
        Assert.AreEqual(first.SignedAcknowledgementXml, duplicate.SignedAcknowledgementXml);

        var issuerTenant = new Tenant("Comercio emisor", "comercio-emisor", "issuer@example.com", "America/Santo_Domingo");
        issuerTenant.UpdateReceiptSettings("Comercio emisor", "101010101", "", "", "", "", "", "Gracias",
            80, true, true, true, "classic", false, "modern", 12, 0, 0, true, true);
        var issuedDocumentId = Guid.NewGuid();
        var approvalRepository = new InMemoryIncomingRepository(issuerTenant, null, issuedDocumentId);
        var approvalService = new DgiiIncomingFiscalReceptionService(parser, approvalRepository,
            new DgiiElectronicFiscalAcknowledgementBuilder(validator), gateway, new InboundTestSecretProtector("", ""));
        const string approvalXml = "<ACECF><DetalleAprobacionComercial><Version>1.0</Version><RNCEmisor>101010101</RNCEmisor><eNCF>E310000000001</eNCF><FechaEmision>06-12-2026</FechaEmision><MontoTotal>118.00</MontoTotal><RNCComprador>131123456</RNCComprador><Estado>1</Estado><FechaHoraAprobacionComercial>06-12-2026 14:31:00</FechaHoraAprobacionComercial></DetalleAprobacionComercial></ACECF>";
        var signedApproval = gateway.SignXml("ACECF", approvalXml, buyer);
        var approvalResult = await approvalService.ReceiveAsync(signedApproval, isCommercialApproval: true);
        Assert.IsNull(approvalResult.SignedAcknowledgementXml);
        Assert.AreEqual(issuedDocumentId, approvalRepository.Stored!.RelatedIssuedDocumentId);
    }

    [TestMethod]
    [DataRow("<ECF><Encabezado/><Encabezado/><Signature xmlns=\"http://www.w3.org/2000/09/xmldsig#\"/></ECF>", "Encabezado")]
    [DataRow("<ECF><Encabezado><IdDoc><TipoeCF>31</TipoeCF><eNCF>E310000000001</eNCF></IdDoc><Emisor><RNCEmisor>101010101</RNCEmisor></Emisor><Comprador><RNCComprador>131123456</RNCComprador><RNCComprador>101010101</RNCComprador></Comprador></Encabezado><Signature xmlns=\"http://www.w3.org/2000/09/xmldsig#\"/></ECF>", "RNCComprador")]
    [DataRow("<ACECF><DetalleAprobacionComercial><RNCEmisor>101010101</RNCEmisor><RNCComprador>131123456</RNCComprador><eNCF>E310000000001</eNCF><Estado>1</Estado><Estado>2</Estado></DetalleAprobacionComercial><Signature xmlns=\"http://www.w3.org/2000/09/xmldsig#\"/></ACECF>", "Estado")]
    public void Duplicate_routing_fields_are_rejected_before_signature_or_storage(string xml, string field)
    {
        var verifier = new NeverVerifyDuplicateXml();
        var parser = new DgiiIncomingFiscalDocumentParser(new DgiiElectronicFiscalXmlValidator(), verifier);
        var exception = Assert.ThrowsException<DomainException>(() => parser.Parse(xml));
        StringAssert.Contains(exception.Message, field);
        StringAssert.Contains(exception.Message, "más de un elemento");
        Assert.AreEqual(0, verifier.Calls);
    }

    private sealed class NeverVerifyDuplicateXml : IDgiiIncomingFiscalSignatureVerifier
    {
        public int Calls { get; private set; }
        public void Verify(string signedXml, string expectedSignerRnc)
        {
            Calls++;
            Assert.Fail("No debe comprobarse la firma de un XML ambiguo.");
        }
    }

    private static X509Certificate2 CreateSigner(X509Certificate2 root, string rnc)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN=Signer {rnc}, SERIALNUMBER={rnc}", key,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        using var publicCertificate = request.Create(root, DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow.AddDays(2), RandomNumberGenerator.GetBytes(16));
        return publicCertificate.CopyWithPrivateKey(key);
    }

    private sealed class InMemoryIncomingRepository(Tenant tenant, ElectronicFiscalProfile? profile,
        Guid? existingIssuedDocumentId = null)
        : IDgiiIncomingFiscalDocumentRepository
    {
        public ReceivedElectronicFiscalDocument? Stored { get; private set; }

        public Task<DgiiIncomingTenant?> FindTenantAsync(string taxIdentifier, CancellationToken cancellationToken = default) =>
            Task.FromResult<DgiiIncomingTenant?>(taxIdentifier == tenant.TaxIdentifier
                ? new(tenant.Id, tenant, profile) : null);

        public Task<IReadOnlyList<ReceivedElectronicFiscalDocument>> GetRecentAsync(int limit,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ReceivedElectronicFiscalDocument>>(Stored is null ? [] : [Stored]);

        public Task<ReceivedElectronicFiscalDocument?> GetAsync(Guid id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Stored?.Id == id ? Stored : null);

        public Task<Guid?> FindIssuedDocumentIdAsync(Guid tenantId, string documentType, string electronicNcf,
            string issuerRnc, string buyerRnc, CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(tenantId == tenant.Id && documentType == electronicNcf[1..3] &&
                issuerRnc == tenant.TaxIdentifier && buyerRnc == "131123456" ? existingIssuedDocumentId : null);

        public Task<DgiiStoredIncomingFiscalDocument> SaveAsync(Guid tenantId, DgiiIncomingFiscalDocument document,
            Guid? relatedIssuedDocumentId, string xmlSha256, string signedXml, string? signedAcknowledgementXml,
            CancellationToken cancellationToken = default)
        {
            if (Stored is not null && Stored.XmlSha256 == xmlSha256)
                return Task.FromResult(new DgiiStoredIncomingFiscalDocument(Stored, true));
            Stored = new ReceivedElectronicFiscalDocument(tenantId, document.DocumentType, document.IssuerRnc,
                document.BuyerRnc, document.ElectronicNcf, document.CommercialState, xmlSha256, signedXml,
                signedAcknowledgementXml, DateTimeOffset.UtcNow, relatedIssuedDocumentId);
            return Task.FromResult(new DgiiStoredIncomingFiscalDocument(Stored, false));
        }
    }

    private sealed class InboundTestSecretProtector(string certificate, string password) : ISecretProtector
    {
        public string Protect(Guid tenantId, string plaintext) => plaintext;
        public string Unprotect(Guid tenantId, string protectedValue) => protectedValue switch
        {
            "certificate" => certificate,
            "password" => password,
            _ => throw new InvalidOperationException("Unexpected test secret.")
        };
    }
}
