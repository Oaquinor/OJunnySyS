using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Abstractions;

public interface IElectronicFiscalCertificationRepository
{
    Task<IReadOnlyList<ElectronicFiscalCertificationAttempt>> GetRecentAsync(int count, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalCertificationAttempt> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalCertificationAttempt> CreateAsync(string scenarioName, string documentType, string xmlSha256,
        Guid actorUserId, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalCertificationAttempt> RecordSubmissionAsync(Guid id, string? trackId, string? responseCode,
        string? message, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalCertificationAttempt> RecordImmediateResultAsync(Guid id, string? responseCode,
        string? status, string? message, CancellationToken cancellationToken = default);
    Task RecordTransportFailureAsync(Guid id, string message, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalCertificationAttempt> RecordStatusAsync(Guid id, string? returnedTrackId, string? responseCode,
        string? status, string? message, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalCertificationAttempt> RecordRecoveredStatusAsync(Guid id, string trackId, string? returnedTrackId,
        string? responseCode, string? status, string? message, CancellationToken cancellationToken = default);
}
