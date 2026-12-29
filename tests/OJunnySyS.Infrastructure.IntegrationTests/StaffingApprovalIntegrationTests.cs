using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.HumanResources;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class StaffingApprovalIntegrationTests
{
    [TestMethod]
    public async Task SequentialApprovalsPersistOnceAndEnforceTenantAndPermissions()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar MySQL aislado.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection!).Options;
        var tenant = NewTenant();
        var foreign = NewTenant();
        var owner = NewUser(tenant.Id, "responsable");
        var hr = NewUser(tenant.Id, "rrhh");
        var reader = NewUser(tenant.Id, "lector");
        var foreignUser = NewUser(foreign.Id, "externo");
        await using (var seed = new StoreDbContext(options))
        {
            await seed.Database.MigrateAsync();
            Assert.IsFalse(seed.Database.HasPendingModelChanges(), "Modelo y snapshot deben coincidir.");
            seed.CurrentTenantId = tenant.Id;
            seed.Tenants.AddRange(tenant, foreign);
            seed.Users.AddRange(owner, hr, reader, foreignUser);
            AddRole(seed, owner, TenantPermissions.RecruitmentRead, TenantPermissions.RecruitmentManage);
            AddRole(seed, hr, TenantPermissions.RecruitmentRead, TenantPermissions.RecruitmentManage, TenantPermissions.RecruitmentHire);
            AddRole(seed, reader, TenantPermissions.RecruitmentRead);
            AddRole(seed, foreignUser, TenantPermissions.RecruitmentRead, TenantPermissions.RecruitmentManage, TenantPermissions.RecruitmentHire);
            await seed.SaveChangesAsync();
        }
        var ownerRepo = Repository(options, tenant.Id, owner.Id);
        var hrRepo = Repository(options, tenant.Id, hr.Id);
        var readRepo = Repository(options, tenant.Id, reader.Id);
        var foreignRepo = Repository(options, foreign.Id, foreignUser.Id);
        var group = Guid.NewGuid();
        await ownerRepo.RequestAsync(new(group, owner.Id, null, "Cobertura autorizable",
            [new RequestedPosition("Analista", 2, "Analizar procesos", [new("Análisis", CompetencyLevel.Avanzado)])], Enum.GetValues<HiringStage>().Take(4).Select(x => new StageRule(x, "", 5, false)).ToArray()));
        var request = (await ownerRepo.LoadAsync()).Requests.Single(x => x.GroupId == group);
        Assert.IsTrue(request.RequiresManagerApproval);
        Assert.AreEqual(owner.Id, (await ownerRepo.LoadAsync()).ActorId);
        Assert.AreEqual(0, (await ownerRepo.LoadAsync()).Vacancies.Count);
        await Assert.ThrowsExactlyAsync<DomainException>(() => hrRepo.DecideAsync(request.Id, true, "Sin primera aprobación"));
        await Assert.ThrowsExactlyAsync<DomainException>(() => hrRepo.ApproveManagerAsync(request.Id, "No soy responsable"));
        await Assert.ThrowsExactlyAsync<DomainException>(() => readRepo.ApproveManagerAsync(request.Id, "Sin permiso"));
        await Assert.ThrowsExactlyAsync<DomainException>(() => foreignRepo.ApproveManagerAsync(request.Id, "Otra empresa"));
        await ownerRepo.ApproveManagerAsync(request.Id, "Necesidad validada");
        await Assert.ThrowsExactlyAsync<DomainException>(() => ownerRepo.DecideAsync(request.Id, true, "No puede autoaprobar RRHH"));
        await Assert.ThrowsExactlyAsync<DomainException>(() => foreignRepo.DecideAsync(request.Id, true, "Otra empresa"));
        var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            try { await hrRepo.DecideAsync(request.Id, true, "RRHH confirma presupuesto"); return true; }
            catch (DomainException) { return false; }
        }));
        Assert.AreEqual(1, attempts.Count(x => x), "Dos decisiones concurrentes deben abrir una sola vacante.");
        await Assert.ThrowsExactlyAsync<DomainException>(() => hrRepo.DecideAsync(request.Id, true, "Reintento"));
        await using var verify = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        var persisted = await verify.StaffingRequests.SingleAsync(x => x.Id == request.Id);
        Assert.AreEqual(owner.Id, persisted.ManagerApprovedBy);
        Assert.AreEqual(hr.Id, persisted.DecidedBy);
        Assert.AreEqual(StaffingStatus.Aprobada, persisted.Status);
        Assert.IsNotNull(persisted.VacancyId);
        Assert.AreEqual(1, await verify.Vacancies.CountAsync());
        Assert.AreEqual(2, (await verify.Vacancies.SingleAsync()).Slots);
        Assert.AreEqual("Analizar procesos", (await hrRepo.FindVacancyAsync(persisted.VacancyId.Value))!.Objective);
        Assert.AreEqual(CompetencyLevel.Avanzado, (await hrRepo.FindVacancyAsync(persisted.VacancyId.Value))!.Competencies()[0].Level);
        Assert.IsNull(await foreignRepo.FindVacancyAsync(persisted.VacancyId.Value));
        var workflow = await verify.SelectionWorkflows.SingleAsync(x => x.VacancyId == persisted.VacancyId.Value);
        Assert.AreEqual(1, workflow.Version);
        Assert.AreEqual(hr.Id, workflow.Author);
        Assert.AreEqual(persisted.RulesJson, workflow.StepsJson);
        var candidacy = await ownerRepo.ApplyAsync(persisted.VacancyId.Value, "Candidato de prueba", "candidate@example.test");
        Assert.AreEqual(1, (await verify.Candidacies.AsNoTracking().SingleAsync(x => x.Id == candidacy)).WorkflowVersion);
        Assert.IsTrue(await verify.TenantAuditEvents.AnyAsync(x => x.EntityId == request.Id && x.ActorUserId == owner.Id));
        Assert.IsTrue(await verify.TenantAuditEvents.AnyAsync(x => x.EntityId == request.Id && x.ActorUserId == hr.Id));
        Assert.AreEqual(0, (await foreignRepo.LoadAsync()).Requests.Count);
    }

    private static Tenant NewTenant() => new("Empresa de prueba", "staffing-" + Guid.NewGuid().ToString("N"),
        Guid.NewGuid().ToString("N") + "@example.test", "America/Santo_Domingo");
    private static ApplicationUser NewUser(Guid tenant, string prefix)
    {
        var email = prefix + Guid.NewGuid().ToString("N") + "@example.test";
        return new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant, DisplayName = prefix,
            UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email, NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true, SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
    }
    private static void AddRole(StoreDbContext db, ApplicationUser user, params string[] permissions)
    {
        var role = new IdentityRole<Guid> { Id = Guid.NewGuid() };
        role.Name = TenantRoleIdentity.CustomRoleName(user.TenantId!.Value, role.Id);
        role.NormalizedName = role.Name.ToUpperInvariant();
        db.Roles.Add(role);
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
        foreach (var permission in permissions)
            db.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = role.Id, ClaimType = TenantPermissions.ClaimType, ClaimValue = permission });
    }
    private static EfRecruitmentRepository Repository(DbContextOptions<StoreDbContext> options, Guid tenant, Guid actor)
    {
        var factory = new Factory(options);
        return new(factory, new Context(tenant, actor), new TenantAccessGuard(factory, new SystemBusinessClock("America/Santo_Domingo")), new EphemeralDataProtectionProvider());
    }
    private sealed class Factory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }
    private sealed class Context(Guid tenant, Guid actor) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenant;
        public Guid? CurrentUserId => actor;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta empresa.");
        public void SetTenantId(Guid? id) => CurrentTenantId = id;
    }
}
