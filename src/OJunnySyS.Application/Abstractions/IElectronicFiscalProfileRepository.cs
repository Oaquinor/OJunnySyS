using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Abstractions;

public interface IElectronicFiscalProfileRepository
{
    Task<ElectronicFiscalProfile?> GetAsync(CancellationToken cancellationToken = default);
    Task<ElectronicFiscalProfile> SaveAsync(DgiiEnvironment environment, string encryptedCertificate,
        string encryptedPassword, string thumbprint, DateTimeOffset expiresAtUtc, bool productionAuthorized,
        long expectedRevision, CancellationToken cancellationToken = default);
}

public interface ISecretProtector
{
    string Protect(Guid tenantId, string plaintext);
    string Unprotect(Guid tenantId, string protectedValue);
}

public sealed record DgiiAuthenticationCheck(bool Authenticated, DateTimeOffset? ExpiresAtUtc, string Message);
public sealed record DgiiSubmissionResponse(string? TrackId, string? ResponseCode, string? Message)
{
    public string? Status { get; init; }
    public string? ElectronicNcf { get; init; }
    public bool? SequenceUsed { get; init; }
}
public sealed record DgiiTrackStatusResponse(string? TrackId, string? ResponseCode, string? Status, string? Message,
    string? IssuerRnc = null, string? ElectronicNcf = null, bool? SequenceUsed = null);
public sealed record DgiiTrackReference(string? TrackId, string? Status, string? ReceivedAt);

public interface IDgiiElectronicInvoicingGateway
{
    Task<DateTimeOffset> AuthenticateAsync(OJunnySyS.Domain.Fiscal.DgiiEnvironment environment,
        System.Security.Cryptography.X509Certificates.X509Certificate2 certificate, CancellationToken cancellationToken = default);
    string SignXml(string documentType, string xml, System.Security.Cryptography.X509Certificates.X509Certificate2 certificate);
    Task<DgiiSubmissionResponse> SubmitAsync(OJunnySyS.Domain.Fiscal.DgiiEnvironment environment,
        System.Security.Cryptography.X509Certificates.X509Certificate2 certificate, string signedXml,
        CancellationToken cancellationToken = default, bool consumerInvoiceSummary = false);
    Task<DgiiSubmissionResponse> SubmitApprovalCommercialAsync(OJunnySyS.Domain.Fiscal.DgiiEnvironment environment,
        System.Security.Cryptography.X509Certificates.X509Certificate2 certificate, string signedXml,
        CancellationToken cancellationToken = default);
    Task<DgiiTrackStatusResponse> QueryTrackIdAsync(OJunnySyS.Domain.Fiscal.DgiiEnvironment environment,
        System.Security.Cryptography.X509Certificates.X509Certificate2 certificate, string trackId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DgiiTrackReference>> QueryTrackIdsAsync(OJunnySyS.Domain.Fiscal.DgiiEnvironment environment,
        System.Security.Cryptography.X509Certificates.X509Certificate2 certificate, string issuerRnc, string electronicNcf,
        CancellationToken cancellationToken = default);
}
