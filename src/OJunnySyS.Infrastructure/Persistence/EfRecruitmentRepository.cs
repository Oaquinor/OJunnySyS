using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.HumanResources;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfRecruitmentRepository(IDbContextFactory<StoreDbContext> factory, ITenantContext scope,
    ITenantAccessGuard guard, Microsoft.AspNetCore.DataProtection.IDataProtectionProvider protection) : IRecruitmentRepository
{
    private Guid Tenant => scope.GetRequiredTenantId();
    private Guid Actor => scope.CurrentUserId ?? throw new DomainException("Inicia sesión para continuar.");

    private Task<bool> AllowedAsync(StoreDbContext db, string permission) =>
        TenantPermissionQueries.UsersWithPermission(db, Tenant, permission, DateTimeOffset.UtcNow)
            .AnyAsync(user => user.Id == Actor);

    private async Task AuthorizeAsync(StoreDbContext db, bool write = true)
    {
        db.CurrentTenantId = Tenant;
        db.CurrentUserId = Actor;
        await guard.EnsureCanOperateAsync(Tenant, Actor, default);
        if (!await AllowedAsync(db, TenantPermissions.RecruitmentRead) || (write && !await AllowedAsync(db, TenantPermissions.RecruitmentManage)))
            throw new DomainException("Tu acceso a Reclutamiento no está activo.");
    }

    public async Task<RecruitmentBoard> LoadAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db, false);
        var manage = await AllowedAsync(db, TenantPermissions.RecruitmentManage);
        var drafts = await AllowedAsync(db, TenantPermissions.DraftRead);
        var zone = await db.Tenants.Where(x => x.Id == Tenant).Select(x => x.TimeZoneId).SingleAsync();
        var interviewers = await Interviewers(db).OrderBy(x => x.DisplayName)
            .Select(x => new Interviewer(x.Id, x.DisplayName)).ToListAsync();
        return new(await db.Vacancies.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToListAsync(),
            await db.Candidacies.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToListAsync(),
            await db.HiringEvents.AsNoTracking().OrderBy(x => x.CreatedAtUtc).ToListAsync(),
            drafts ? await db.EmployeeDrafts.AsNoTracking().OrderBy(x => x.Name).ToListAsync() : [],
            await AllowedAsync(db, TenantPermissions.RecruitmentHire), manage, drafts, zone,
            manage ? interviewers : [], await db.InterviewRevisions.AsNoTracking().OrderBy(x => x.Sequence).ToListAsync(),
            await db.StaffingRequests.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToListAsync(),
            manage ? await db.SelectionEvidence.AsNoTracking().OrderByDescending(x => x.Sequence).ThenByDescending(x => x.CreatedAtUtc)
                .Select(x => new EvidenceSummary(x.Id, x.CandidacyId, x.Stage, x.Comment, x.Fulfilled,
                    x.Reviewer, x.CreatedAtUtc, x.ProtectedFile != null, x.WorkflowVersion, x.Step, x.Sequence, x.Kind)).ToListAsync() : [],
            await db.SelectionWorkflows.AsNoTracking().OrderByDescending(x => x.Version).ToListAsync()) { ActorId = Actor };
    }

    public async Task<Vacancy?> FindVacancyAsync(Guid vacancy)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db, false);
        return await db.Vacancies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == vacancy);
    }

    public async Task<Guid> OpenAsync(string title, int slots, string objective = "", IReadOnlyList<CompetencyRequirement>? competencies = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        if (!await AllowedAsync(db, TenantPermissions.RecruitmentHire))
            throw new DomainException("Solicita la aprobación de la vacante.");
        var vacancy = new Vacancy(Tenant, title, slots, objective, competencies);
        db.Vacancies.Add(vacancy);
        await db.SaveChangesAsync();
        return vacancy.Id;
    }

    private async Task<Vacancy> LockVacancyAsync(StoreDbContext db, Guid id) =>
        await db.Vacancies.FromSqlInterpolated($"SELECT * FROM Vacancies WHERE TenantId = {Tenant} AND Id = {id} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Vacante no disponible.");

    public async Task<Guid> ApplyAsync(Guid vacancyId, string name, string email)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var candidate = new Candidacy(await LockVacancyAsync(db, vacancyId), name, email);
        if (await db.Candidacies.AnyAsync(x => x.VacancyId == vacancyId && x.Email == candidate.Email))
            throw new DomainException("Este correo ya tiene una candidatura para la vacante.");
        var version = await LatestAsync(db, vacancyId);
        if (version > 0) candidate.UseWorkflow(version);
        db.Candidacies.Add(candidate);
        db.HiringEvents.Add(new HiringEvent(candidate, Actor, HiringStage.Postulación, "Candidatura registrada"));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return candidate.Id;
    }

    private IQueryable<ApplicationUser> Interviewers(StoreDbContext db)
    {
        var readers = TenantPermissionQueries.UsersWithPermission(db, Tenant, TenantPermissions.RecruitmentRead, DateTimeOffset.UtcNow);
        return TenantPermissionQueries.UsersWithPermission(db, Tenant, TenantPermissions.RecruitmentManage, DateTimeOffset.UtcNow)
            .Where(x => readers.Any(r => r.Id == x.Id));
    }

    public async Task ScheduleAsync(InterviewCommand command)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var candidate = await db.Candidacies.FromSqlInterpolated($"SELECT * FROM Candidacies WHERE TenantId = {Tenant} AND Id = {command.CandidateId} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Candidatura no disponible.");
        var last = await db.InterviewRevisions.Where(x => x.CandidacyId == candidate.Id)
            .OrderByDescending(x => x.Sequence).FirstOrDefaultAsync();
        if ((last?.Sequence ?? 0) != command.ExpectedSequence)
            throw new DomainException("La cita cambió. Actualiza antes de continuar.");
        var zone = await db.Tenants.Where(x => x.Id == Tenant).Select(x => x.TimeZoneId).SingleAsync();
        DateTimeOffset instant;
        string name;
        Guid interviewer;
        if (command.Action is InterviewAction.Programada or InterviewAction.Reprogramada)
        {
            var person = await Interviewers(db).SingleOrDefaultAsync(x => x.Id == command.InterviewerId)
                ?? throw new DomainException("Selecciona un entrevistador autorizado de la empresa.");
            var local = DateTime.SpecifyKind(command.LocalTime, DateTimeKind.Unspecified);
            var tz = TimeZoneInfo.FindSystemTimeZoneById(zone);
            if (tz.IsAmbiguousTime(local) || tz.IsInvalidTime(local))
                throw new DomainException("La hora local es ambigua o inexistente. Elige otra.");
            instant = TimeZoneInfo.ConvertTimeToUtc(local, tz);
            if (instant <= DateTimeOffset.UtcNow) throw new DomainException("Programa la entrevista para una fecha futura.");
            interviewer = person.Id;
            name = person.DisplayName;
            if (candidate.Stage == HiringStage.Postulación)
            {
                await EnsureEvidenceAsync(db, candidate);
                db.HiringEvents.Add(candidate.Advance(Actor, HiringStage.Postulación, HiringStage.Entrevista, command.Reason, null));
            }
        }
        else
        {
            if (last is null) throw new DomainException("No hay una cita para actualizar.");
            instant = last.ScheduledUtc;
            zone = last.TimeZoneId;
            interviewer = last.InterviewerId;
            name = last.InterviewerName;
            if (command.Action == InterviewAction.Realizada && instant > DateTimeOffset.UtcNow)
                throw new DomainException("La hora de la entrevista todavía no ha llegado.");
        }
        db.InterviewRevisions.Add(new InterviewRevision(candidate, Actor, last, command.Action, instant, zone, interviewer, name, command.Reason));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task AdvanceAsync(Guid id, HiringStage expected, HiringStage next, string note)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AuthorizeAsync(db);
        if (next == HiringStage.Contratación && !await AllowedAsync(db, TenantPermissions.RecruitmentHire))
            throw new DomainException("Se requiere permiso de contratación.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var candidate = await db.Candidacies.FromSqlInterpolated($"SELECT * FROM Candidacies WHERE TenantId = {Tenant} AND Id = {id} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Candidatura no disponible.");
        if (next == HiringStage.Entrevista)
            throw new DomainException("Programa una entrevista desde la agenda.");
        if (candidate.Stage == HiringStage.Entrevista)
        {
            var last = await db.InterviewRevisions.Where(x => x.CandidacyId == id).OrderByDescending(x => x.Sequence).FirstOrDefaultAsync();
            if (last?.Action is InterviewAction.Programada or InterviewAction.Reprogramada ||
                last?.Action == InterviewAction.Cancelada && next != HiringStage.Descartada)
                throw new DomainException("Finaliza la entrevista o cancélala antes de descartar.");
        }
        if (next == HiringStage.Contratación && candidate.DraftId.HasValue) return;
        if (next != HiringStage.Descartada) await EnsureEvidenceAsync(db, candidate);
        EmployeeDraft? draft = null;
        if (next == HiringStage.Contratación)
        {
            var vacancy = await LockVacancyAsync(db, candidate.VacancyId);
            vacancy.Fill();
            draft = await db.EmployeeDrafts.SingleOrDefaultAsync(x => x.Email == candidate.Email);
            if (draft is null)
            {
                draft = new EmployeeDraft(candidate);
                db.EmployeeDrafts.Add(draft);
            }
            else if (!string.Equals(draft.Name, candidate.Name, StringComparison.OrdinalIgnoreCase))
                throw new DomainException("El correo pertenece a un borrador con otro nombre. Verifica la identidad.");
        }
        db.HiringEvents.Add(candidate.Advance(Actor, expected, next, note, draft));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
