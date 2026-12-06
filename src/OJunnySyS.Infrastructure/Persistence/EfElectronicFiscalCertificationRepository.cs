using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfElectronicFiscalCertificationRepository(IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext, ITenantAccessGuard tenantAccess) : IElectronicFiscalCertificationRepository
{
    public async Task<IReadOnlyList<ElectronicFiscalCertificationAttempt>> GetRecentAsync(int count,
        CancellationToken cancellationToken = default)
    {
        var db = await CreateDbContextAsync(cancellationToken);
        await using (db)
            return await db.ElectronicFiscalCertificationAttempts.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc)
                .Take(Math.Clamp(count, 1, 100)).ToArrayAsync(cancellationToken);
    }

    public async Task<ElectronicFiscalCertificationAttempt> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var db = await CreateDbContextAsync(cancellationToken);
        await using (db)
            return await db.ElectronicFiscalCertificationAttempts.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new DomainException("El escenario no existe en esta empresa.");
    }

    public async Task<ElectronicFiscalCertificationAttempt> CreateAsync(string scenarioName, string documentType,
        string xmlSha256, Guid actorUserId, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        if (tenantContext.CurrentUserId != actorUserId) throw new DomainException("El usuario responsable no coincide con la sesión activa.");
        var db = await CreateDbContextAsync(cancellationToken);
        await using (db)
        {
            var duplicate = await db.ElectronicFiscalCertificationAttempts.AsNoTracking()
                .SingleOrDefaultAsync(x => x.XmlSha256 == xmlSha256, cancellationToken);
            if (duplicate is not null)
            {
                var trackIdMessage = string.IsNullOrWhiteSpace(duplicate.TrackId) ? string.Empty : $" TrackId: {duplicate.TrackId}.";
                throw new DomainException($"Este XML ya tiene un intento registrado ({duplicate.Status}). Consulta el historial y CerteCF antes de reenviarlo.{trackIdMessage}");
            }
            var attempt = new ElectronicFiscalCertificationAttempt(tenantId, scenarioName, documentType, xmlSha256, actorUserId);
            db.ElectronicFiscalCertificationAttempts.Add(attempt);
            await db.SaveChangesAsync(cancellationToken);
            return attempt;
        }
    }

    public Task<ElectronicFiscalCertificationAttempt> RecordSubmissionAsync(Guid id, string? trackId, string? responseCode,
        string? message, CancellationToken cancellationToken = default) => UpdateAsync(id,
        attempt => attempt.RecordSubmission(trackId, responseCode, message, DateTimeOffset.UtcNow), cancellationToken);

    public Task<ElectronicFiscalCertificationAttempt> RecordImmediateResultAsync(Guid id, string? responseCode,
        string? status, string? message, CancellationToken cancellationToken = default) => UpdateAsync(id,
        attempt => attempt.RecordImmediateResult(responseCode, status, message, DateTimeOffset.UtcNow), cancellationToken);

    public Task RecordTransportFailureAsync(Guid id, string message, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, attempt => attempt.RecordTransportFailure(message), cancellationToken);

    public Task<ElectronicFiscalCertificationAttempt> RecordStatusAsync(Guid id, string? returnedTrackId, string? responseCode,
        string? status, string? message, CancellationToken cancellationToken = default) => UpdateAsync(id,
        attempt => attempt.RecordStatus(returnedTrackId, responseCode, status, message, DateTimeOffset.UtcNow), cancellationToken);

    public Task<ElectronicFiscalCertificationAttempt> RecordRecoveredStatusAsync(Guid id, string trackId, string? returnedTrackId,
        string? responseCode, string? status, string? message, CancellationToken cancellationToken = default) => UpdateAsync(id,
        attempt => attempt.RecordRecoveredStatus(trackId, returnedTrackId, responseCode, status, message, DateTimeOffset.UtcNow), cancellationToken);

    private async Task<ElectronicFiscalCertificationAttempt> UpdateAsync(Guid id, Action<ElectronicFiscalCertificationAttempt> update,
        CancellationToken cancellationToken)
    {
        var db = await CreateDbContextAsync(cancellationToken);
        await using (db)
        {
            var attempt = await db.ElectronicFiscalCertificationAttempts.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new DomainException("El escenario no existe en esta empresa.");
            update(attempt);
            await db.SaveChangesAsync(cancellationToken);
            return attempt;
        }
    }

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }
}
