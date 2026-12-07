using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Infrastructure.Fiscal;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class ElectronicFiscalLocalCertificateValidationTests
{
    [TestMethod]
    public void Checks_ephemeral_pfx_xsd_and_xml_signature_without_network_or_persistence()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=OJunnySyS local validation test", key,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
        var pfx = generated.Export(X509ContentType.Pkcs12, "local-test-password");
        var validator = new DgiiElectronicFiscalXmlValidator();
        var networkHandler = new RejectNetworkHandler();
        using var http = new HttpClient(networkHandler);
        var repository = new NoPersistenceProfileRepository();
        var protector = new NoProtectionUseSecretProtector();
        var gateway = new DgiiElectronicInvoicingGateway(http, validator);
        var service = new ElectronicFiscalProfileService(repository, protector, gateway,
            new DgiiConsumerInvoiceXmlBuilder(validator), new NoTenantContext());

        var result = service.ValidateCertificateLocally(pfx, "local-test-password");

        Assert.AreEqual(generated.Thumbprint, result.CertificateThumbprint);
        StringAssert.Contains(result.CertificateSubject, "OJunnySyS local validation test");
        StringAssert.Contains(result.CertificateIssuer, "OJunnySyS local validation test");
        Assert.IsTrue(result.CertificateNotBeforeUtc <= DateTimeOffset.UtcNow);
        Assert.IsTrue(result.CertificateExpiresAtUtc > DateTimeOffset.UtcNow);
        Assert.IsTrue(result.SignedXmlLength > 0);
        Assert.IsTrue(result.XsdValid);
        Assert.IsTrue(result.SignatureValid);
        Assert.AreEqual(0, repository.ReadCount);
        Assert.AreEqual(0, repository.WriteCount);
        Assert.AreEqual(0, protector.CallCount);
        Assert.AreEqual(0, networkHandler.RequestCount);
    }

    [TestMethod]
    public void Optionally_validates_an_operator_supplied_pfx_without_network_or_persistence()
    {
        var certificatePath = Environment.GetEnvironmentVariable("OJUNNYSYS_LOCAL_CERTIFICATE_PATH");
        var password = Environment.GetEnvironmentVariable("OJUNNYSYS_LOCAL_CERTIFICATE_PASSWORD");
        if (string.IsNullOrWhiteSpace(certificatePath) || string.IsNullOrWhiteSpace(password))
            Assert.Inconclusive("Define OJUNNYSYS_LOCAL_CERTIFICATE_PATH and OJUNNYSYS_LOCAL_CERTIFICATE_PASSWORD to validate a certificate locally.");

        var pfx = File.ReadAllBytes(certificatePath);
        try
        {
            var validator = new DgiiElectronicFiscalXmlValidator();
            var networkHandler = new RejectNetworkHandler();
            using var http = new HttpClient(networkHandler);
            var repository = new NoPersistenceProfileRepository();
            var protector = new NoProtectionUseSecretProtector();
            var gateway = new DgiiElectronicInvoicingGateway(http, validator);
            var service = new ElectronicFiscalProfileService(repository, protector, gateway,
                new DgiiConsumerInvoiceXmlBuilder(validator), new NoTenantContext());

            var result = service.ValidateCertificateLocally(pfx, password);

            Assert.IsTrue(result.XsdValid);
            Assert.IsTrue(result.SignatureValid);
            Assert.IsTrue(result.CertificateNotBeforeUtc <= DateTimeOffset.UtcNow);
            Assert.IsTrue(result.CertificateExpiresAtUtc > DateTimeOffset.UtcNow);
            Assert.IsTrue(result.SignedXmlLength > 0);
            Assert.AreEqual(0, repository.ReadCount);
            Assert.AreEqual(0, repository.WriteCount);
            Assert.AreEqual(0, protector.CallCount);
            Assert.AreEqual(0, networkHandler.RequestCount);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pfx);
        }
    }

    [TestMethod]
    public void Rejects_a_wrong_password_without_persisting_or_sending_anything()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=OJunnySyS local validation test", key,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
        var pfx = generated.Export(X509ContentType.Pkcs12, "local-test-password");
        var validator = new DgiiElectronicFiscalXmlValidator();
        var networkHandler = new RejectNetworkHandler();
        using var http = new HttpClient(networkHandler);
        var repository = new NoPersistenceProfileRepository();
        var protector = new NoProtectionUseSecretProtector();
        var service = new ElectronicFiscalProfileService(repository, protector,
            new DgiiElectronicInvoicingGateway(http, validator), new DgiiConsumerInvoiceXmlBuilder(validator), new NoTenantContext());

        Assert.ThrowsExactly<CryptographicException>(() => service.ValidateCertificateLocally(pfx, "wrong-password"));
        Assert.AreEqual(0, repository.ReadCount);
        Assert.AreEqual(0, repository.WriteCount);
        Assert.AreEqual(0, protector.CallCount);
        Assert.AreEqual(0, networkHandler.RequestCount);
    }

    private sealed class NoPersistenceProfileRepository : IElectronicFiscalProfileRepository
    {
        public int ReadCount { get; private set; }
        public int WriteCount { get; private set; }
        public Task<ElectronicFiscalProfile?> GetAsync(CancellationToken cancellationToken = default)
        {
            ReadCount++;
            throw new AssertFailedException("La validación local no debe leer el perfil persistido.");
        }
        public Task<ElectronicFiscalProfile> SaveAsync(DgiiEnvironment environment, string encryptedCertificate,
            string encryptedPassword, string thumbprint, DateTimeOffset expiresAtUtc, bool productionAuthorized,
            long expectedRevision, CancellationToken cancellationToken = default)
        {
            WriteCount++;
            throw new AssertFailedException("La validación local no debe guardar el PFX.");
        }
    }

    private sealed class NoProtectionUseSecretProtector : ISecretProtector
    {
        public int CallCount { get; private set; }
        public string Protect(Guid tenantId, string plaintext) { CallCount++; throw new AssertFailedException("No debe cifrar ni guardar el PFX."); }
        public string Unprotect(Guid tenantId, string protectedValue) { CallCount++; throw new AssertFailedException("No debe leer el PFX guardado."); }
    }

    private sealed class NoTenantContext : ITenantContext
    {
        public Guid? CurrentTenantId => null;
        public Guid? CurrentUserId => null;
        public Guid GetRequiredTenantId() => throw new AssertFailedException("La validación local no usa el tenant ni persiste datos.");
        public void SetTenantId(Guid? tenantId) => throw new AssertFailedException("La validación local no debe cambiar el tenant.");
    }

    private sealed class RejectNetworkHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            throw new AssertFailedException("La validación local no debe enviar peticiones HTTP.");
        }
    }
}
