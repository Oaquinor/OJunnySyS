using System.Security.Cryptography;
using System.Security.Cryptography.Xml;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Services;

public sealed class ElectronicFiscalProfileService(IElectronicFiscalProfileRepository repository, ISecretProtector protector,
    IDgiiElectronicInvoicingGateway dgiiGateway, IDgiiConsumerInvoiceXmlBuilder invoiceXmlBuilder, ITenantContext tenantContext)
{
    public async Task<ElectronicFiscalProfileDto?> GetAsync(CancellationToken cancellationToken = default)
    {
        var profile = await repository.GetAsync(cancellationToken);
        return profile is null ? null : new(profile.Environment, profile.CertificateThumbprint,
            profile.CertificateExpiresAtUtc, profile.ProductionAuthorized, profile.Revision, true);
    }

    public async Task<ElectronicFiscalProfileDto> ConfigureAsync(ConfigureElectronicFiscalProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.PfxCertificate is not { Length: > 0 and <= 1_000_000 })
            throw new DomainException("El archivo PKCS#12 debe pesar como máximo 1 MB.");
        if (string.IsNullOrWhiteSpace(request.CertificatePassword) || request.CertificatePassword.Length > 1024)
            throw new DomainException("La contraseña del certificado es obligatoria.");

        using var certificate = X509CertificateLoader.LoadPkcs12(request.PfxCertificate, request.CertificatePassword,
            X509KeyStorageFlags.EphemeralKeySet);
        using var privateKey = certificate.GetRSAPrivateKey();
        if (privateKey is null) throw new DomainException("El certificado debe incluir una clave privada RSA para firmar XML.");
        var now = DateTimeOffset.UtcNow;
        if (certificate.NotBefore.ToUniversalTime() > now || certificate.NotAfter.ToUniversalTime() <= now)
            throw new DomainException("El certificado no está vigente en este momento.");

        var tenantId = tenantContext.GetRequiredTenantId();
        var saved = await repository.SaveAsync(request.Environment, protector.Protect(tenantId, Convert.ToBase64String(request.PfxCertificate)),
            protector.Protect(tenantId, request.CertificatePassword), certificate.Thumbprint, certificate.NotAfter.ToUniversalTime(),
            request.ProductionAuthorized, request.ExpectedRevision, cancellationToken);
        return new(saved.Environment, saved.CertificateThumbprint, saved.CertificateExpiresAtUtc,
            saved.ProductionAuthorized, saved.Revision, true);
    }

    public ElectronicFiscalLocalCertificateCheckDto ValidateCertificateLocally(byte[] pfxCertificate, string certificatePassword)
    {
        if (pfxCertificate is not { Length: > 0 and <= 1_000_000 })
            throw new DomainException("El archivo PKCS#12 debe pesar como máximo 1 MB.");
        if (string.IsNullOrWhiteSpace(certificatePassword) || certificatePassword.Length > 1024)
            throw new DomainException("La contraseña del certificado es obligatoria.");

        using var certificate = X509CertificateLoader.LoadPkcs12(pfxCertificate, certificatePassword,
            X509KeyStorageFlags.EphemeralKeySet);
        using var privateKey = certificate.GetRSAPrivateKey();
        if (privateKey is null) throw new DomainException("El certificado debe incluir una clave privada RSA para firmar XML.");
        var now = DateTimeOffset.UtcNow;
        var expiresAt = certificate.NotAfter.ToUniversalTime();
        if (certificate.NotBefore.ToUniversalTime() > now || expiresAt <= now)
            throw new DomainException("El certificado no está vigente en este momento.");

        var issuedAt = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-4));
        var sample = new DgiiConsumerInvoiceDraft("101010101", "Comercio de prueba SRL", "Av. Demo 1", null,
            null, null, "Consumidor final", null, null, "E320000000001", issuedAt, issuedAt.AddSeconds(1),
            "01", "1", [new("1", 118m)],
            [new("SKU-PRUEBA", "Artículo de prueba", 1, 100m, 0m, 100m, 18m, DgiiTaxIndicator.Itbis18Percent, 0.18m)],
            IssuerMunicipality: "010100", IssuerProvince: "010000");
        var unsignedXml = invoiceXmlBuilder.Build(sample);
        var signedXml = dgiiGateway.SignXml("32", unsignedXml, certificate);

        var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        document.LoadXml(signedXml);
        var signatureNode = document.GetElementsByTagName("Signature", SignedXml.XmlDsigNamespaceUrl)
            .OfType<XmlElement>().SingleOrDefault()
            ?? throw new DomainException("La firma XML no se generó correctamente.");
        var signature = new SignedXml(document);
        signature.LoadXml(signatureNode);
        if (!signature.CheckSignature(certificate, verifySignatureOnly: true))
            throw new DomainException("La firma XML no pudo verificarse con la clave pública del certificado.");

        return new(certificate.Thumbprint, certificate.Subject, certificate.Issuer,
            certificate.NotBefore.ToUniversalTime(), expiresAt, signedXml.Length,
            XsdValid: true, SignatureValid: true);
    }

    public async Task<DgiiAuthenticationCheck> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        var profile = await repository.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura primero el certificado digital de esta empresa.");
        using var certificate = LoadCertificate(profile);
        var expiresAt = await dgiiGateway.AuthenticateAsync(profile.Environment, certificate, cancellationToken);
        return new(true, expiresAt, $"Autenticación DGII completada para {profile.Environment}; token válido hasta {expiresAt.ToLocalTime():dd/MM/yyyy HH:mm}.");
    }

    public async Task<DgiiSubmissionResponse> SubmitCertificationScenarioAsync(string documentType, string unsignedXml,
        CancellationToken cancellationToken = default)
    {
        var signedXml = await SignCertificationScenarioAsync(documentType, unsignedXml, cancellationToken);
        return await SubmitSignedCertificationScenarioAsync(signedXml, cancellationToken);
    }

    public async Task<string> SignCertificationScenarioAsync(string documentType, string unsignedXml,
        CancellationToken cancellationToken = default)
    {
        var profile = await repository.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura primero el certificado digital de esta empresa.");
        if (profile.Environment != DgiiEnvironment.Certification)
            throw new DomainException("Selecciona el ambiente Certificación antes de transmitir escenarios DGII.");
        using var certificate = LoadCertificate(profile);
        return dgiiGateway.SignXml(documentType, unsignedXml, certificate);
    }

    public async Task<ElectronicFiscalLocalSigningResult> ValidateXmlLocallyAsync(
        string documentType, string unsignedXml, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(unsignedXml) || unsignedXml.Length > 2_000_000)
            throw new DomainException("El XML del escenario está vacío o supera el máximo de 2 MB.");
        var profile = await repository.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura primero el certificado digital de esta empresa.");
        using var certificate = LoadCertificate(profile);
        var now = DateTimeOffset.UtcNow;
        if (certificate.NotBefore.ToUniversalTime() > now || certificate.NotAfter.ToUniversalTime() <= now)
            throw new DomainException("El certificado digital no está vigente en este momento.");

        // SignXml validates the DGII XSD and creates the XML signature locally; it never calls the gateway's network methods.
        var signedXml = dgiiGateway.SignXml(documentType, unsignedXml, certificate);
        return new(signedXml, certificate.Thumbprint, certificate.NotAfter.ToUniversalTime());
    }

    public async Task<DgiiSubmissionResponse> SubmitSignedCertificationScenarioAsync(string signedXml,
        CancellationToken cancellationToken = default)
    {
        var profile = await repository.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura primero el certificado digital de esta empresa.");
        if (profile.Environment != DgiiEnvironment.Certification)
            throw new DomainException("Selecciona el ambiente Certificación antes de transmitir escenarios DGII.");
        using var certificate = LoadCertificate(profile);
        return await dgiiGateway.SubmitAsync(profile.Environment, certificate, signedXml, cancellationToken);
    }

    public async Task<DgiiSubmissionResponse> SubmitSignedApprovalCommercialScenarioAsync(string signedXml,
        CancellationToken cancellationToken = default)
    {
        var profile = await repository.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura primero el certificado digital de esta empresa.");
        if (profile.Environment != DgiiEnvironment.Certification)
            throw new DomainException("Selecciona el ambiente Certificación antes de transmitir aprobaciones comerciales.");
        using var certificate = LoadCertificate(profile);
        return await dgiiGateway.SubmitApprovalCommercialAsync(profile.Environment, certificate, signedXml, cancellationToken);
    }

    public async Task<DgiiTrackStatusResponse> QueryCertificationScenarioAsync(string trackId,
        CancellationToken cancellationToken = default)
    {
        var profile = await repository.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura primero el certificado digital de esta empresa.");
        if (profile.Environment != DgiiEnvironment.Certification)
            throw new DomainException("La consulta de escenarios solo está disponible en el ambiente Certificación.");
        using var certificate = LoadCertificate(profile);
        return await dgiiGateway.QueryTrackIdAsync(profile.Environment, certificate, trackId, cancellationToken);
    }

    public async Task<string> ValidateAndSignXmlAsync(string documentType, string unsignedXml,
        CancellationToken cancellationToken = default)
    {
        var profile = await repository.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura primero el certificado digital de esta empresa.");
        EnsureProfileCanIssue(profile);
        using var certificate = LoadCertificate(profile);
        return dgiiGateway.SignXml(documentType, unsignedXml, certificate);
    }

    public async Task<DgiiSubmissionResponse> SubmitDocumentAsync(string signedXml, bool consumerInvoiceSummary,
        CancellationToken cancellationToken = default, DgiiEnvironment? expectedEnvironment = null)
    {
        var profile = await repository.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura primero el certificado digital de esta empresa.");
        EnsureProfileCanIssue(profile);
        if (expectedEnvironment.HasValue && expectedEnvironment.Value != profile.Environment)
            throw new DomainException("El ambiente de emisión cambió. No se transmitió el documento.");
        using var certificate = LoadCertificate(profile);
        return await dgiiGateway.SubmitAsync(profile.Environment, certificate, signedXml, cancellationToken, consumerInvoiceSummary);
    }

    public async Task<DgiiTrackStatusResponse> QueryDocumentAsync(string trackId, string environment, CancellationToken cancellationToken = default)
    {
        var profile = await repository.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura primero el certificado digital de esta empresa.");
        if (!Enum.TryParse<DgiiEnvironment>(environment, true, out var documentEnvironment))
            throw new DomainException("El ambiente guardado para este e-CF no es válido.");
        using var certificate = LoadCertificate(profile);
        return await dgiiGateway.QueryTrackIdAsync(documentEnvironment, certificate, trackId, cancellationToken);
    }

    public async Task<IReadOnlyList<DgiiTrackReference>> QueryDocumentTrackIdsAsync(string environment,
        string issuerRnc, string electronicNcf, CancellationToken cancellationToken = default)
    {
        var profile = await repository.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura primero el certificado digital de esta empresa.");
        if (!Enum.TryParse<DgiiEnvironment>(environment, true, out var documentEnvironment))
            throw new DomainException("El ambiente guardado para este e-CF no es válido.");
        using var certificate = LoadCertificate(profile);
        return await dgiiGateway.QueryTrackIdsAsync(documentEnvironment, certificate, issuerRnc, electronicNcf, cancellationToken);
    }

    private static void EnsureProfileCanIssue(ElectronicFiscalProfile profile)
    {
        if (profile.CertificateExpiresAtUtc <= DateTimeOffset.UtcNow)
            throw new DomainException("El certificado digital configurado ya venció.");
        if (profile.Environment == DgiiEnvironment.Production && !profile.ProductionAuthorized)
            throw new DomainException("La empresa no confirmó autorización de emisión en producción.");
    }

    private X509Certificate2 LoadCertificate(ElectronicFiscalProfile profile)
    {
        var pfx = Convert.FromBase64String(protector.Unprotect(profile.TenantId, profile.EncryptedCertificate));
        var password = protector.Unprotect(profile.TenantId, profile.EncryptedCertificatePassword);
        var certificate = X509CertificateLoader.LoadPkcs12(pfx, password, X509KeyStorageFlags.EphemeralKeySet);
        if (!string.Equals(certificate.Thumbprint, profile.CertificateThumbprint, StringComparison.OrdinalIgnoreCase))
        {
            certificate.Dispose();
            throw new DomainException("La huella del certificado cargado ya no coincide con la configuración guardada.");
        }
        return certificate;
    }
}
