using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Fiscal;

public enum DgiiEnvironment { Test, Certification, Production }

/// <summary>One tenant's DGII connection. Certificate values are protected before reaching this aggregate.</summary>
public sealed class ElectronicFiscalProfile : TenantEntity
{
    private ElectronicFiscalProfile() { }

    public ElectronicFiscalProfile(Guid tenantId, DgiiEnvironment environment, string encryptedCertificate,
        string encryptedCertificatePassword, string certificateThumbprint, DateTimeOffset certificateExpiresAtUtc,
        bool productionAuthorized) : base(tenantId)
    {
        Configure(environment, encryptedCertificate, encryptedCertificatePassword, certificateThumbprint,
            certificateExpiresAtUtc, productionAuthorized);
    }

    public DgiiEnvironment Environment { get; private set; }
    public string EncryptedCertificate { get; private set; } = string.Empty;
    public string EncryptedCertificatePassword { get; private set; } = string.Empty;
    public string CertificateThumbprint { get; private set; } = string.Empty;
    public DateTimeOffset CertificateExpiresAtUtc { get; private set; }
    public bool ProductionAuthorized { get; private set; }
    public long Revision { get; private set; }

    public void Configure(DgiiEnvironment environment, string encryptedCertificate, string encryptedCertificatePassword,
        string certificateThumbprint, DateTimeOffset certificateExpiresAtUtc, bool productionAuthorized)
    {
        if (!Enum.IsDefined(environment)) throw new DomainException("El ambiente DGII no es válido.");
        if (string.IsNullOrWhiteSpace(encryptedCertificate) || encryptedCertificate.Length > 1_500_000 ||
            string.IsNullOrWhiteSpace(encryptedCertificatePassword) || encryptedCertificatePassword.Length > 4096)
            throw new DomainException("Carga un certificado PFX válido con su contraseña.");
        if (string.IsNullOrWhiteSpace(certificateThumbprint) || certificateThumbprint.Length > 80)
            throw new DomainException("No se pudo verificar la huella del certificado.");
        if (certificateExpiresAtUtc <= DateTimeOffset.UtcNow) throw new DomainException("El certificado digital está vencido.");
        if (environment == DgiiEnvironment.Production && !productionAuthorized)
            throw new DomainException("Producción requiere confirmar que esta empresa ya está autorizada por la DGII como emisor electrónico.");
        Environment = environment;
        EncryptedCertificate = encryptedCertificate;
        EncryptedCertificatePassword = encryptedCertificatePassword;
        CertificateThumbprint = certificateThumbprint.Trim().ToUpperInvariant();
        CertificateExpiresAtUtc = certificateExpiresAtUtc.ToUniversalTime();
        ProductionAuthorized = productionAuthorized;
        Revision++;
        MarkUpdated();
    }
}
