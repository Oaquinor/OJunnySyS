using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;
namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class FixedAssetApprovalIntegrationTests
{
    [TestMethod]
    public async Task ApprovalFreezesAssetUsesSourceOnlyOnceAndDoesNotPost()
    {
        var conn = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(conn)) Assert.Inconclusive("Configura MySQL de pruebas aislado.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(conn!).Options;
        var tenant = NewTenant(); var other = NewTenant();
        var author = NewUser(tenant.Id); var second = NewUser(tenant.Id); var denied = NewUser(tenant.Id); var foreign = NewUser(other.Id);
        var date = new DateOnly(2026, 2, 12);
        var asset = new FixedAsset(tenant.Id, "EQ1", "Equipo", "IT", date, 1000, 100, 12, "Oficina");
        var secondAsset = new FixedAsset(tenant.Id, "EQ2", "Otro equipo", "IT", date, 1000, 100, 12, "Oficina");
        var acquisition = new ChartAccount(tenant.Id, "1100", "Activo", AccountType.Asset);
        var accumulated = new ChartAccount(tenant.Id, "1190", "Acumulada", AccountType.Asset);
        var expense = new ChartAccount(tenant.Id, "6100", "Depreciación", AccountType.Expense);
        var payable = new ChartAccount(tenant.Id, "2100", "Por pagar", AccountType.Liability);
        var journal = new JournalEntry(tenant.Id, "JE-1", date, "Adquisición", author.Id,
            [new(tenant.Id, acquisition.Id, acquisition.Code, acquisition.Name, 1000, 0), new(tenant.Id, payable.Id, payable.Code, payable.Name, 0, 1000)]);
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            Assert.IsFalse(db.Database.HasPendingModelChanges());
            db.Tenants.AddRange(tenant, other); db.Users.AddRange(author, second, denied, foreign);
            foreach (var user in new[] { author, second, foreign })
            {
                var role = new IdentityRole<Guid> { Id = Guid.NewGuid() }; role.Name = TenantRoleIdentity.CustomRoleName(user.TenantId!.Value, role.Id); role.NormalizedName = role.Name.ToUpperInvariant();
                db.Roles.Add(role); db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
                db.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = role.Id, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.AccountingManage });
            }
            await db.SaveChangesAsync(); db.CurrentTenantId = tenant.Id;
            db.FixedAssets.AddRange(asset, secondAsset); db.ChartAccounts.AddRange(acquisition, accumulated, expense, payable);
            db.JournalEntries.Add(journal); await db.SaveChangesAsync();
        }
        var factory = new Factory(options);
        EfFixedAssetRepository Repo(Guid t, Guid a) => new(factory, new Context(t,a), new TenantAccessGuard(factory, new SystemBusinessClock("America/Santo_Domingo")));
        var repo = Repo(tenant.Id,author.Id); var rival = Repo(tenant.Id,second.Id);
        var request = new ApproveFixedAssetRequest(0, journal.Id, acquisition.Id, accumulated.Id, expense.Id, new(2026,3,1), true,true);
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() => Repo(tenant.Id,denied.Id).ApproveAsync(asset.Id,request));
        await Assert.ThrowsExactlyAsync<DomainException>(() => Repo(other.Id,foreign.Id).ApproveAsync(asset.Id,request));
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => repo.ApproveAsync(asset.Id,request with { ExpectedRevision = 1 }));
        await Assert.ThrowsExactlyAsync<DomainException>(() => repo.ApproveAsync(asset.Id,request with { ConfirmedContraAsset = false }));
        Assert.IsNull(await repo.GetApprovalAsync(asset.Id));
        async Task<bool> Attempt(EfFixedAssetRepository repository, Guid id) { try { await repository.ApproveAsync(id, request); return true; } catch (DomainException) { return false; } }
        var attempts = await Task.WhenAll(Attempt(repo,asset.Id),Attempt(rival,secondAsset.Id));
        Assert.AreEqual(1, attempts.Count(x=>x));
        var winner = attempts[0] ? asset : secondAsset;
        Assert.IsNotNull(await repo.GetApprovalAsync(winner.Id));
        await Assert.ThrowsExactlyAsync<DomainException>(() => repo.SetActiveAsync(winner.Id,new(false,0)));
        await Assert.ThrowsExactlyAsync<DomainException>(() => repo.UpdateAsync(winner.Id,new(winner.Code,winner.Name,winner.Category,date,900,100,12,"Oficina",null,0)));
        await using var verify = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        var persisted = await verify.FixedAssetApprovals.SingleAsync();
        Assert.AreEqual(winner.Id,persisted.AssetId); Assert.AreEqual(1000m,persisted.Cost);
        Assert.AreEqual(1,await verify.JournalEntries.CountAsync());
        Assert.IsTrue(await verify.TenantAuditEvents.AnyAsync(x => x.EntityId == persisted.Id && x.ActorUserId == persisted.ApprovedBy));
        Assert.IsNull(await Repo(other.Id,foreign.Id).GetApprovalAsync(winner.Id));
    }
    private static Tenant NewTenant() => new("Prueba activos", "asset-"+Guid.NewGuid().ToString("N"), Guid.NewGuid()+"@example.test", "America/Santo_Domingo");
    private static ApplicationUser NewUser(Guid tenant) { var email=Guid.NewGuid()+"@example.test"; return new() { Id=Guid.NewGuid(),TenantId=tenant,DisplayName="QA",Email=email,NormalizedEmail=email.ToUpperInvariant(),UserName=email,NormalizedUserName=email.ToUpperInvariant(),EmailConfirmed=true,SecurityStamp=Guid.NewGuid().ToString(),ConcurrencyStamp=Guid.NewGuid().ToString() }; }
    private sealed class Factory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    { public StoreDbContext CreateDbContext()=>new(options); public Task<StoreDbContext> CreateDbContextAsync(CancellationToken ct=default)=>Task.FromResult(CreateDbContext()); }
    private sealed class Context(Guid tenant,Guid actor) : ITenantContext
    { public Guid? CurrentTenantId { get; private set; }=tenant; public Guid? CurrentUserId=>actor; public Guid GetRequiredTenantId()=>CurrentTenantId!.Value; public void SetTenantId(Guid? id)=>CurrentTenantId=id; }
}
