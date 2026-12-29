using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.HumanResources;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfRecruitmentRepository
{
    public async Task RequestAsync(StaffingCommand request)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        var zone = await db.Tenants.Where(x => x.Id == Tenant).Select(x => x.TimeZoneId).SingleAsync();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, zone).DateTime);
        if (request.RequiredBy < today || request.Positions.Count is < 1 or > 20 ||
            request.Positions.Select(x => x.Title.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Positions.Count)
            throw new DomainException("Revisa la fecha requerida e indica entre uno y veinte puestos distintos.");
        var owner = await Interviewers(db).SingleOrDefaultAsync(x => x.Id == request.Owner)
            ?? throw new DomainException("Selecciona un responsable autorizado.");
        if (await db.StaffingRequests.AnyAsync(x => x.GroupId == request.Group))
            throw new DomainException("La solicitud ya fue registrada. Actualiza la lista.");
        foreach (var position in request.Positions)
            db.StaffingRequests.Add(new StaffingRequest(Tenant, request.Group, Actor, owner.Id, owner.DisplayName,
                request.RequiredBy, request.Reason, position.Title, position.Slots, request.Rules, requiresManagerApproval: true, objective: position.Objective, competencies: position.Competencies));
        await db.SaveChangesAsync();
    }

    public async Task AssignAsync(Guid request, Guid expectedOwner, DateOnly? expectedDue, Guid owner, DateOnly? due)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync();
        var line = await db.StaffingRequests.FromSqlInterpolated(
            $"SELECT * FROM StaffingRequests WHERE TenantId={Tenant} AND Id={request} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Solicitud no disponible.");
        if (line.OwnerId != expectedOwner || line.RequiredBy != expectedDue)
            throw new DomainException("La asignación cambió. Actualiza la lista antes de editar.");
        var person = await Interviewers(db).SingleOrDefaultAsync(x => x.Id == owner)
            ?? throw new DomainException("Selecciona un responsable activo y autorizado de tu empresa.");
        var zone = await db.Tenants.Where(x => x.Id == Tenant).Select(x => x.TimeZoneId).SingleAsync();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, zone).DateTime);
        line.Reassign(person.Id, person.DisplayName, due, today);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task ApproveManagerAsync(Guid request, string reason)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync();
        var line = await db.StaffingRequests.FromSqlInterpolated(
            $"SELECT * FROM StaffingRequests WHERE TenantId={Tenant} AND Id={request} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Solicitud no disponible.");
        await AuthorizeAsync(db);
        line.ApproveManager(Actor, reason);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task DecideAsync(Guid request, bool accept, string reason)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        if (!await AllowedAsync(db, TenantPermissions.RecruitmentHire))
            throw new DomainException("No tienes permiso para aprobar solicitudes.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var line = await db.StaffingRequests.FromSqlInterpolated(
            $"SELECT * FROM StaffingRequests WHERE TenantId={Tenant} AND Id={request} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Solicitud no disponible.");
        await AuthorizeAsync(db);
        if (!await AllowedAsync(db, TenantPermissions.RecruitmentHire))
            throw new DomainException("Tu permiso para aprobar solicitudes ya no está activo.");
        if (accept && !await Interviewers(db).AnyAsync(x => x.Id == line.OwnerId))
            throw new DomainException("El responsable ya no está autorizado. Edita la asignación antes de aprobar.");
        var vacancy = line.Decide(Actor, accept, reason);
        if (vacancy != null)
        {
            db.Vacancies.Add(vacancy);
            if (line.RequiresManagerApproval)
                db.SelectionWorkflows.Add(new SelectionWorkflow(vacancy, Actor, 1, line.Decision!, line.Rules()));
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static Task<int> LatestAsync(StoreDbContext db, Guid vacancy) =>
        db.SelectionWorkflows.Where(x => x.VacancyId == vacancy).OrderByDescending(x => x.Version)
            .Select(x => x.Version).FirstOrDefaultAsync();

    public async Task PublishAsync(Guid vacancy, int current, IReadOnlyList<StageRule> steps, string reason)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        if (!await AllowedAsync(db, TenantPermissions.RecruitmentHire)) throw new DomainException("Sin permiso de aprobación.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var job = await LockVacancyAsync(db, vacancy);
        if (current != await LatestAsync(db, vacancy)) throw new DomainException("Actualiza antes de publicar otra versión.");
        db.SelectionWorkflows.Add(new SelectionWorkflow(job, Actor, current + 1, reason, steps));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task MigrateAsync(Guid person, HiringStage stage, int version, string note)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        if (!await AllowedAsync(db, TenantPermissions.RecruitmentHire)) throw new DomainException("Sin permiso de aprobación.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var candidate = await db.Candidacies.FromSqlInterpolated(
            $"SELECT * FROM Candidacies WHERE TenantId={Tenant} AND Id={person} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Candidatura no disponible.");
        await LockVacancyAsync(db, candidate.VacancyId);
        if (candidate.Stage != stage || version != await LatestAsync(db, candidate.VacancyId) || string.IsNullOrWhiteSpace(note))
            throw new DomainException("Revisa el motivo, la etapa y la versión.");
        var old = candidate.WorkflowVersion;
        candidate.UseWorkflow(version);
        var sequence = await db.SelectionEvidence.CountAsync(x => x.CandidacyId == person);
        db.SelectionEvidence.Add(new SelectionEvidence(candidate, Actor, $"Cambio de flujo v{old} a v{version}. {note}", false, null, -1, sequence + 1));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static async Task<StageRule[]> RulesAsync(StoreDbContext db, Candidacy candidate)
    {
        IReadOnlyList<StageRule>? rules;
        if (candidate.WorkflowVersion == 0)
        {
            var line = await db.StaffingRequests.AsNoTracking().SingleOrDefaultAsync(x => x.VacancyId == candidate.VacancyId);
            rules = line?.Rules();
        }
        else
        {
            var workflow = await db.SelectionWorkflows.AsNoTracking().SingleAsync(x =>
                x.VacancyId == candidate.VacancyId && x.Version == candidate.WorkflowVersion);
            rules = workflow.Steps();
        }
        return rules?.Where(x => x.Stage == candidate.Stage).ToArray() ?? [];
    }

    private static async Task EnsureEvidenceAsync(StoreDbContext db, Candidacy candidate)
    {
        var rules = await RulesAsync(db, candidate);
        var reviews = await db.SelectionEvidence.Where(x => x.CandidacyId == candidate.Id && x.Stage == candidate.Stage
                && x.WorkflowVersion == candidate.WorkflowVersion)
            .OrderByDescending(x => x.Sequence).ThenByDescending(x => x.CreatedAtUtc)
            .Select(x => new { x.Step, x.Fulfilled, File = x.ProtectedFile != null }).ToListAsync();
        for (int i = 0; i < rules.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(rules[i].Requirement)) continue;
            var last = reviews.FirstOrDefault(x => x.Step == i);
            if (last == null || !last.Fulfilled || (rules[i].RequireFile && !last.File))
                throw new DomainException("Falta validar el requisito de esta etapa con su evidencia.");
        }
    }

    private IDataProtector FileKey(Guid id) => protection.CreateProtector("OJunnySyS.Recruitment.Evidence.v1", Tenant.ToString("N"), id.ToString("N"));

    public async Task RecordAsync(Guid person, HiringStage stage, int version, int step, string comment, bool fulfilled, byte[]? pdf, EvidenceKind? kind = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var candidate = await db.Candidacies.FromSqlInterpolated(
            $"SELECT * FROM Candidacies WHERE TenantId={Tenant} AND Id={person} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Candidatura no disponible.");
        if (candidate.Stage != stage || stage >= HiringStage.Contratación)
            throw new DomainException("Etapa cerrada o modificada. Actualiza el expediente.");
        if (pdf != null) EvidencePdf.Validate(pdf);
        var rules = await RulesAsync(db, candidate);
        if (candidate.WorkflowVersion != version || step < 0 || step >= Math.Max(1, rules.Length))
            throw new DomainException("El flujo cambió. Actualiza la candidatura.");
        var history = await db.SelectionEvidence.Where(x => x.CandidacyId == person)
            .OrderByDescending(x => x.Sequence).ThenByDescending(x => x.CreatedAtUtc)
            .Select(x => new { x.Stage, x.WorkflowVersion, x.Step, x.Fulfilled }).ToListAsync();
        for (int i = 0; i < step; i++)
            if (history.FirstOrDefault(x => x.Stage == stage && x.WorkflowVersion == version && x.Step == i)?.Fulfilled != true)
                throw new DomainException("Completa primero las revisiones anteriores.");
        if (fulfilled && pdf == null && rules.ElementAtOrDefault(step)?.RequireFile == true)
            throw new DomainException("Este requisito exige un documento.");
        db.SelectionEvidence.Add(new SelectionEvidence(candidate, Actor, comment, fulfilled,
            pdf == null ? null : FileKey(person).Protect(pdf), step, history.Count + 1, kind));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task<byte[]> DownloadAsync(Guid evidence)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        var record = await db.SelectionEvidence.AsNoTracking().SingleOrDefaultAsync(x => x.Id == evidence)
            ?? throw new DomainException("Evidencia no disponible.");
        if (record.ProtectedFile == null) throw new DomainException("Documento no disponible.");
        return FileKey(record.CandidacyId).Unprotect(record.ProtectedFile);
    }
}
