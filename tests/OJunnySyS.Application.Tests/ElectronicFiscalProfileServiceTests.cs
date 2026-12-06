using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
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

    [TestMethod]
    public async Task Local_certification_validation_signs_xml_without_network_submission_or_saved_attempt()
    {
        var profile = CreateProfile(DgiiEnvironment.Test, out var certificate);
        using (certificate)
        {
            var gateway = new FakeGateway();
            var tenantContext = new FakeTenantContext(Guid.NewGuid(), profile.TenantId);
            var repository = new FakeCertificationRepository(tenantContext);
            var profileService = new ElectronicFiscalProfileService(new FakeProfileRepository(profile), new PassThroughSecretProtector(), gateway, new FakeInvoiceXmlBuilder(), tenantContext);
            var service = new ElectronicFiscalCertificationService(repository, profileService, tenantContext);

            var result = await service.ValidateScenarioLocallyAsync("31", "<scenario/> ");

            Assert.AreEqual("31", result.DocumentType);
            Assert.AreEqual(Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("<scenario/> "))), result.XmlSha256);
            Assert.AreEqual(profile.CertificateThumbprint, result.CertificateThumbprint);
            Assert.IsTrue(result.SignedXmlLength > 0);
            Assert.AreEqual(0, gateway.SubmissionCount, "Local validation must never transmit the scenario to DGII.");
            Assert.AreEqual(0, (await repository.GetRecentAsync(100)).Count, "Local validation must not create a certification attempt.");
        }
    }

    [TestMethod]
    public async Task Commercial_approval_records_DGII_synchronous_result_without_a_track_id()
    {
        var profile = CreateProfile(DgiiEnvironment.Certification, out var certificate);
        using (certificate)
        {
            var gateway = new FakeGateway();
            var tenantContext = new FakeTenantContext(Guid.NewGuid(), profile.TenantId);
            var repository = new FakeCertificationRepository(tenantContext);
            var profileService = new ElectronicFiscalProfileService(new FakeProfileRepository(profile), new PassThroughSecretProtector(), gateway, new FakeInvoiceXmlBuilder(), tenantContext);
            var service = new ElectronicFiscalCertificationService(repository, profileService, tenantContext);

            var approval = await service.SubmitScenarioAsync("ACECF.xml", "ACECF", "<ACECF/> ");

            Assert.AreEqual(ElectronicFiscalCertificationStatus.Accepted, approval.Status);
            Assert.IsNull(approval.TrackId, "DGII returns an immediate approval result instead of an e-CF TrackId.");
            Assert.AreEqual(1, gateway.ApprovalSubmissionCount);
            Assert.AreEqual(0, gateway.SubmissionCount, "ACECF must use the commercial approval service, never the e-CF route.");
            Assert.AreEqual(1, (await repository.GetRecentAsync(100)).Count);
        }
    }

    [TestMethod]
    public async Task Certification_scenario_history_persists_hash_and_track_id_without_xml_payload()
    {
        var profile = CreateProfile(DgiiEnvironment.Certification, out var certificate);
        using (certificate)
        {
            var gateway = new FakeGateway();
            var userId = Guid.NewGuid();
            var tenantContext = new FakeTenantContext(userId, Guid.NewGuid());
            var repository = new FakeCertificationRepository(tenantContext);
            var profileService = new ElectronicFiscalProfileService(new FakeProfileRepository(profile), new PassThroughSecretProtector(), gateway, new FakeInvoiceXmlBuilder(), tenantContext);
            var service = new ElectronicFiscalCertificationService(repository, profileService, tenantContext);

            var submitted = await service.SubmitScenarioAsync("Scenario-31.xml", "31", "<scenario/> ");
            var refreshed = await service.QueryAsync(submitted.Id);

            Assert.AreEqual("TRACK-123", refreshed.TrackId);
            Assert.AreEqual(ElectronicFiscalCertificationStatus.Accepted, refreshed.Status);
            Assert.AreEqual(Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("<scenario/> "))), refreshed.XmlSha256);
            Assert.AreEqual(1, refreshed.SubmissionAttempts);
            Assert.IsTrue(gateway.Submitted);
            var duplicate = await Assert.ThrowsExactlyAsync<DomainException>(() =>
                service.SubmitScenarioAsync("Scenario-31.xml", "31", "<scenario/> "));
            Assert.IsTrue(duplicate.Message.Contains("ya tiene un intento", StringComparison.OrdinalIgnoreCase));
            Assert.AreEqual(1, gateway.SubmissionCount, "An XML scenario with a stored TrackId must not be transmitted twice.");
        }
    }

    [TestMethod]
    public async Task Failed_certification_transport_can_recover_and_query_certecf_track_id_without_resubmitting_xml()
    {
        var profile = CreateProfile(DgiiEnvironment.Certification, out var certificate);
        using (certificate)
        {
            var gateway = new FakeGateway();
            var userId = Guid.NewGuid();
            var tenantContext = new FakeTenantContext(userId, Guid.NewGuid());
            var repository = new FakeCertificationRepository(tenantContext);
            var profileService = new ElectronicFiscalProfileService(new FakeProfileRepository(profile), new PassThroughSecretProtector(), gateway, new FakeInvoiceXmlBuilder(), tenantContext);
            var service = new ElectronicFiscalCertificationService(repository, profileService, tenantContext);
            var attempt = await repository.CreateAsync("Scenario-31.xml", "31", new string('B', 64), userId);
            await repository.RecordTransportFailureAsync(attempt.Id, "No se confirmó la respuesta DGII.");

            var recovered = await service.RecoverAndQueryAsync(attempt.Id, "TRACK-RECOVERED");

            Assert.AreEqual("TRACK-RECOVERED", recovered.TrackId);
            Assert.AreEqual(ElectronicFiscalCertificationStatus.Accepted, recovered.Status);
            Assert.AreEqual(1, recovered.SubmissionAttempts);
            Assert.AreEqual("TRACK-RECOVERED", gateway.QueriedTrackId);
            Assert.AreEqual(0, gateway.SubmissionCount, "Recovery queries CerteCF and never resubmits the scenario XML.");
            await Assert.ThrowsExactlyAsync<DomainException>(() => service.RecoverAndQueryAsync(attempt.Id, "TRACK-ANOTHER"));
        }
    }

    private static ElectronicFiscalProfileService CreateService(ElectronicFiscalProfile profile, FakeGateway gateway) =>
        new(new FakeProfileRepository(profile), new PassThroughSecretProtector(), gateway, new FakeInvoiceXmlBuilder(), new FakeTenantContext());

    private sealed class FakeInvoiceXmlBuilder : IDgiiConsumerInvoiceXmlBuilder
    {
        public string Build(DgiiConsumerInvoiceDraft draft) => "<ECF/>";
        public DgiiConsumerInvoiceSummary BuildSummary(string signedEcfXml) => throw new NotSupportedException();
    }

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

    private sealed class FakeTenantContext(Guid? userId = null, Guid? tenantId = null) : ITenantContext
    {
        public Guid? CurrentTenantId => tenantId;
        public Guid? CurrentUserId => userId;
        public Guid GetRequiredTenantId() => tenantId ?? throw new NotSupportedException();
        public void SetTenantId(Guid? tenantId) => throw new NotSupportedException();
    }

    private sealed class FakeCertificationRepository(ITenantContext tenantContext) : IElectronicFiscalCertificationRepository
    {
        private ElectronicFiscalCertificationAttempt? _attempt;
        public Task<IReadOnlyList<ElectronicFiscalCertificationAttempt>> GetRecentAsync(int count, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ElectronicFiscalCertificationAttempt>>(_attempt is null ? [] : [_attempt]);
        public Task<ElectronicFiscalCertificationAttempt> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_attempt is { } attempt && attempt.Id == id ? attempt : throw new DomainException("missing"));
        public Task<ElectronicFiscalCertificationAttempt> CreateAsync(string scenarioName, string documentType, string xmlSha256,
            Guid actorUserId, CancellationToken cancellationToken = default)
        {
            if (_attempt?.XmlSha256 == xmlSha256) throw new DomainException("Este XML ya tiene un intento registrado.");
            _attempt = new ElectronicFiscalCertificationAttempt(tenantContext.GetRequiredTenantId(), scenarioName, documentType, xmlSha256, actorUserId);
            return Task.FromResult(_attempt);
        }
        public async Task<ElectronicFiscalCertificationAttempt> RecordSubmissionAsync(Guid id, string? trackId, string? responseCode, string? message,
            CancellationToken cancellationToken = default)
        {
            (await GetAsync(id, cancellationToken)).RecordSubmission(trackId, responseCode, message, DateTimeOffset.UtcNow);
            return await GetAsync(id, cancellationToken);
        }
        public async Task<ElectronicFiscalCertificationAttempt> RecordImmediateResultAsync(Guid id, string? responseCode, string? status,
            string? message, CancellationToken cancellationToken = default)
        {
            (await GetAsync(id, cancellationToken)).RecordImmediateResult(responseCode, status, message, DateTimeOffset.UtcNow);
            return await GetAsync(id, cancellationToken);
        }
        public async Task RecordTransportFailureAsync(Guid id, string message, CancellationToken cancellationToken = default)
        {
            (await GetAsync(id, cancellationToken)).RecordTransportFailure(message);
        }
        public async Task<ElectronicFiscalCertificationAttempt> RecordStatusAsync(Guid id, string? returnedTrackId, string? responseCode,
            string? status, string? message, CancellationToken cancellationToken = default)
        {
            (await GetAsync(id, cancellationToken)).RecordStatus(returnedTrackId, responseCode, status, message, DateTimeOffset.UtcNow);
            return await GetAsync(id, cancellationToken);
        }
        public async Task<ElectronicFiscalCertificationAttempt> RecordRecoveredStatusAsync(Guid id, string trackId, string? returnedTrackId,
            string? responseCode, string? status, string? message, CancellationToken cancellationToken = default)
        {
            (await GetAsync(id, cancellationToken)).RecordRecoveredStatus(trackId, returnedTrackId, responseCode, status, message, DateTimeOffset.UtcNow);
            return await GetAsync(id, cancellationToken);
        }
    }

    private sealed class FakeGateway : IDgiiElectronicInvoicingGateway
    {
        public bool Submitted { get; private set; }
        public int SubmissionCount { get; private set; }
        public int ApprovalSubmissionCount { get; private set; }
        public string? QueriedTrackId { get; private set; }
        public Task<DateTimeOffset> AuthenticateAsync(DgiiEnvironment environment, X509Certificate2 certificate, CancellationToken cancellationToken = default) => Task.FromResult(DateTimeOffset.UtcNow.AddMinutes(5));
        public string SignXml(string documentType, string xml, X509Certificate2 certificate) => $"<signed type=\"{documentType}\">{xml}</signed>";
        public Task<DgiiSubmissionResponse> SubmitAsync(DgiiEnvironment environment, X509Certificate2 certificate, string signedXml, CancellationToken cancellationToken = default, bool consumerInvoiceSummary = false)
        {
            Submitted = environment == DgiiEnvironment.Certification && signedXml.Contains("<signed", StringComparison.Ordinal);
            if (Submitted) SubmissionCount++;
            return Task.FromResult(new DgiiSubmissionResponse("TRACK-123", "0", "Recibido"));
        }
        public Task<DgiiSubmissionResponse> SubmitApprovalCommercialAsync(DgiiEnvironment environment, X509Certificate2 certificate,
            string signedXml, CancellationToken cancellationToken = default)
        {
            ApprovalSubmissionCount++;
            return Task.FromResult(new DgiiSubmissionResponse(null, "1", "Aprobación comercial validada") { Status = "1" });
        }
        public Task<DgiiTrackStatusResponse> QueryTrackIdAsync(DgiiEnvironment environment, X509Certificate2 certificate, string trackId, CancellationToken cancellationToken = default)
        {
            QueriedTrackId = trackId;
            return Task.FromResult(new DgiiTrackStatusResponse(trackId, "0", "Aceptado", "Escenario aceptado"));
        }
        public Task<IReadOnlyList<DgiiTrackReference>> QueryTrackIdsAsync(DgiiEnvironment environment, X509Certificate2 certificate,
            string issuerRnc, string electronicNcf, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DgiiTrackReference>>([]);
    }
}
