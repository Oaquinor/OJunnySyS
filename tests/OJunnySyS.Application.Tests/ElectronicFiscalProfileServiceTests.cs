using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class ElectronicFiscalProfileServiceTests
{
    [TestMethod]
    public async Task Certification_scenario_is_rejected_outside_certification_environment()
    {
        var profile = CreateProfile(DgiiEnvironment.Test, out _);
        var gateway = new FakeGateway();
        var service = CreateService(profile, gateway);

        var exception = await Assert.ThrowsExactlyAsync<DomainException>(() =>
            service.SubmitCertificationScenarioAsync("31", "<ECF/>"));

        Assert.IsTrue(exception.Message.Contains("ambiente Certificación", StringComparison.Ordinal));
        Assert.IsFalse(gateway.Submitted);
    }

    [TestMethod]
    public async Task Certification_scenario_uses_stored_tenant_certificate_and_queries_track_id()
    {
        var profile = CreateProfile(DgiiEnvironment.Certification, out var certificate);
        using (certificate)
        {
            var gateway = new FakeGateway();
            var service = CreateService(profile, gateway);

            var submitted = await service.SubmitCertificationScenarioAsync("31", "<valid-scenario/>");
            var status = await service.QueryCertificationScenarioAsync(submitted.TrackId!);

            Assert.AreEqual("TRACK-123", submitted.TrackId);
            Assert.AreEqual("TRACK-123", gateway.QueriedTrackId);
            Assert.AreEqual("Aceptado", status.Status);
            Assert.IsTrue(gateway.Submitted);
        }
    }

    private static ElectronicFiscalProfileService CreateService(ElectronicFiscalProfile profile, FakeGateway gateway) =>
        new(new FakeProfileRepository(profile), new PassThroughSecretProtector(), gateway, new FakeTenantContext());

    private static ElectronicFiscalProfile CreateProfile(DgiiEnvironment environment, out X509Certificate2 certificate)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=OJunnySyS test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
        var pfx = generated.Export(X509ContentType.Pkcs12, "test-password");
        certificate = X509CertificateLoader.LoadPkcs12(pfx, "test-password", X509KeyStorageFlags.EphemeralKeySet);
        var tenantId = Guid.NewGuid();
        return new ElectronicFiscalProfile(tenantId, environment, Convert.ToBase64String(pfx), "test-password",
            certificate.Thumbprint, certificate.NotAfter.ToUniversalTime(), false);
    }

    private sealed class FakeProfileRepository(ElectronicFiscalProfile profile) : IElectronicFiscalProfileRepository
    {
        public Task<ElectronicFiscalProfile?> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult<ElectronicFiscalProfile?>(profile);
        public Task<ElectronicFiscalProfile> SaveAsync(DgiiEnvironment environment, string encryptedCertificate, string encryptedPassword,
            string thumbprint, DateTimeOffset expiresAtUtc, bool productionAuthorized, long expectedRevision, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class PassThroughSecretProtector : ISecretProtector
    {
        public string Protect(Guid tenantId, string plaintext) => plaintext;
        public string Unprotect(Guid tenantId, string protectedValue) => protectedValue;
    }

    private sealed class FakeTenantContext : ITenantContext
    {
        public Guid? CurrentTenantId => null;
        public Guid? CurrentUserId => null;
        public Guid GetRequiredTenantId() => throw new NotSupportedException();
        public void SetTenantId(Guid? tenantId) => throw new NotSupportedException();
    }

    private sealed class FakeGateway : IDgiiElectronicInvoicingGateway
    {
        public bool Submitted { get; private set; }
        public string? QueriedTrackId { get; private set; }
        public Task<DateTimeOffset> AuthenticateAsync(DgiiEnvironment environment, X509Certificate2 certificate, CancellationToken cancellationToken = default) => Task.FromResult(DateTimeOffset.UtcNow.AddMinutes(5));
        public string SignXml(string documentType, string xml, X509Certificate2 certificate) => $"<signed type=\"{documentType}\">{xml}</signed>";
        public Task<DgiiSubmissionResponse> SubmitAsync(DgiiEnvironment environment, X509Certificate2 certificate, string signedXml, CancellationToken cancellationToken = default)
        {
            Submitted = environment == DgiiEnvironment.Certification && signedXml.Contains("<signed", StringComparison.Ordinal);
            return Task.FromResult(new DgiiSubmissionResponse("TRACK-123", "0", "Recibido"));
        }
        public Task<DgiiTrackStatusResponse> QueryTrackIdAsync(DgiiEnvironment environment, X509Certificate2 certificate, string trackId, CancellationToken cancellationToken = default)
        {
            QueriedTrackId = trackId;
            return Task.FromResult(new DgiiTrackStatusResponse(trackId, "0", "Aceptado", "Escenario aceptado"));
        }
    }
}
