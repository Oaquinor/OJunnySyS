using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Domain.HumanResources;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class PayrollAdjustmentIntegrationTests
{
    [TestMethod]
    public async Task Adjustment_lines_persist_with_tenant_scope_and_calculated_totals()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa nómina " + suffix, "payroll-" + suffix,
            "payroll-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa nómina " + suffix, "payroll-other-" + suffix,
            "payroll-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var employee = new PayrollEmployee(tenant.Id, "PAY-" + suffix[..8], "Persona de prueba", 100m);
        var period = new PayrollAccrual(employee, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15),
            10, 25m, 20m, Guid.NewGuid());
        period.AddAdjustment(PayrollAdjustmentType.Earning, "Turno extra", 10m);
        period.AddAdjustment(PayrollAdjustmentType.Deduction, "Anticipo manual", 5m);

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.AddRange(tenant, otherTenant);
            db.PayrollEmployees.Add(employee);
            db.PayrollAccruals.Add(period);
            await db.SaveChangesAsync();
        }

        await using (var db = new StoreDbContext(options))
        {
            db.CurrentTenantId = tenant.Id;
            var saved = await db.PayrollAccruals.AsNoTracking().Include(x => x.Adjustments).SingleAsync(x => x.Id == period.Id);
            // 100 × 10 días + bono legacy 25 + ingreso detallado 10; deducciones 20 + 5.
            Assert.AreEqual(1035m, saved.Gross);
            Assert.AreEqual(25m, saved.TotalDeduction);
            Assert.AreEqual(1010m, saved.Net);
            Assert.AreEqual(2, saved.Adjustments.Count);
            CollectionAssert.AreEquivalent(new[] { "Turno extra", "Anticipo manual" }, saved.Adjustments.Select(x => x.Description).ToArray());
        }

        await using (var db = new StoreDbContext(options))
        {
            db.CurrentTenantId = otherTenant.Id;
            Assert.AreEqual(0, await db.PayrollAccruals.Include(x => x.Adjustments).CountAsync());
            Assert.AreEqual(0, await db.PayrollAdjustments.CountAsync());
        }
    }

    [TestMethod]
    public async Task CorrectDraft_RequiresPermissionAndFreshSnapshotAndPreservesOneAccrual()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Corrección de nómina " + suffix, "revise-" + suffix, "revise-" + suffix + "@example.test", "America/Santo_Domingo");
        var employee = new PayrollEmployee(tenant.Id, "EMP", "Persona de prueba", 100m);
        var actor = User("manager");
        var denied = User("denied");
        ApplicationUser User(string prefix)
        {
            var email = $"{prefix}-{suffix}@example.test";
            return new ApplicationUser
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = prefix, UserName = email,
                NormalizedUserName = email.ToUpperInvariant(), Email = email, NormalizedEmail = email.ToUpperInvariant(),
                EmailConfirmed = true, SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
            };
        }
        var roleId = Guid.NewGuid();
        var role = new IdentityRole<Guid> { Id = roleId, Name = TenantRoleIdentity.CustomRoleName(tenant.Id, roleId) };

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant);
            db.PayrollEmployees.Add(employee);
            db.Users.AddRange(actor, denied);
            db.Roles.Add(role);
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = actor.Id, RoleId = roleId });
            db.RoleClaims.AddRange(
                new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = TenantRoleIdentity.ActiveClaimType, ClaimValue = "true" },
                new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.PayrollManage });
            await db.SaveChangesAsync();
        }
        var clock = new TestClock();
        var factory = new TestFactory(options);
        var repository = new EfPayrollRepository(factory, new TestScope(tenant.Id, actor.Id), new AllowGuard(), clock);
        var forbidden = new EfPayrollRepository(factory, new TestScope(tenant.Id, denied.Id), new AllowGuard(), clock);
        var start = new DateOnly(2026, 1, 1);
        var end = new DateOnly(2026, 1, 10);
        await repository.CalculateAsync(employee.Id, start, end, 5, 0m, 0m,
            [new(PayrollAdjustmentType.Earning, "Original", 10m)]);
        var draft = (await repository.LoadAsync()).Periods.Single();
        var snapshot = draft.DraftToken();
        await Assert.ThrowsExactlyAsync<DomainException>(() => forbidden.ReviseAsync(draft.Id, snapshot, start, end, 6, 0m, 0m));
        await repository.ReviseAsync(draft.Id, snapshot, start, end, 6, 10m, 5m,
            [new(PayrollAdjustmentType.Earning, "Corregido", 10m)]);
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => repository.ReviewAsync(draft.Id, snapshot));
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => repository.ReviseAsync(draft.Id, snapshot, start, end, 5, 0m, 0m));
        var fresh = (await repository.LoadAsync()).Periods.Single();
        Assert.AreEqual(draft.Id, fresh.Id);
        Assert.AreEqual(615m, fresh.Net);
        Assert.AreEqual("Corregido", fresh.Adjustments.Single().Description);
        await repository.ReviewAsync(fresh.Id, fresh.DraftToken());
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => repository.ReviseAsync(fresh.Id, fresh.DraftToken(), start, end, 6, 0m, 0m));
        await using var verify = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        Assert.AreEqual(1, await verify.PayrollAccruals.CountAsync());
        Assert.AreEqual(1, await verify.PayrollAdjustments.CountAsync());
        Assert.AreEqual(1, await verify.TenantAuditEvents.CountAsync(x => x.EntityId == draft.Id && x.EventCode == "PayrollDraftRevised"));
        Assert.AreEqual(0, await verify.JournalEntries.CountAsync());
    }

    private sealed class TestFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }
    private sealed class TestScope(Guid tenant, Guid actor) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenant;
        public Guid? CurrentUserId => actor;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new InvalidOperationException();
        public void SetTenantId(Guid? id) => CurrentTenantId = id;
    }
    private sealed class AllowGuard : ITenantAccessGuard
    {
        public Task EnsureCanOperateAsync(Guid tenantId, Guid? userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
    private sealed class TestClock : IBusinessClock
    {
        public DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(Today, Today);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
             new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
    }
}
