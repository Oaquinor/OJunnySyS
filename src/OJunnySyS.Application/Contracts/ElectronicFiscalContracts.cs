using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Contracts;

public sealed record ElectronicFiscalProfileDto(DgiiEnvironment Environment, string CertificateThumbprint,
    DateTimeOffset CertificateExpiresAtUtc, bool ProductionAuthorized, long Revision, bool IsConfigured);

public sealed record ConfigureElectronicFiscalProfileRequest(DgiiEnvironment Environment, byte[] PfxCertificate,
    string CertificatePassword, bool ProductionAuthorized, long ExpectedRevision);

public sealed record ElectronicFiscalSequenceDto(Guid Id, string DocumentType, long FirstNumber, long LastNumber,
    long NextNumber, DateOnly ValidThrough, bool IsActive, bool IsExhausted, long Remaining, long Revision);

public sealed record CreateElectronicFiscalSequenceRequest(string DocumentType, long FirstNumber, long LastNumber,
    DateOnly ValidThrough);
