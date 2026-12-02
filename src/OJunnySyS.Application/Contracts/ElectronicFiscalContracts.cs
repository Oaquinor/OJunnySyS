using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Contracts;

public sealed record ElectronicFiscalProfileDto(DgiiEnvironment Environment, string CertificateThumbprint,
    DateTimeOffset CertificateExpiresAtUtc, bool ProductionAuthorized, long Revision, bool IsConfigured);

public sealed record ConfigureElectronicFiscalProfileRequest(DgiiEnvironment Environment, byte[] PfxCertificate,
    string CertificatePassword, bool ProductionAuthorized, long ExpectedRevision);
