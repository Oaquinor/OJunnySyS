using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Cooperatives;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;
namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class CooperativeIntegrationTests
{
    [TestMethod]
    public async Task Ledger_entry_points_enforce_authorization_tenant_idempotency_and_atomic_balance()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para pruebas MySQL aisladas.");
        var observer = new TenantLockObserver();
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection!).AddInterceptors(observer).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Cooperativa prueba", "coop-" + suffix, "coop-" + suffix + "@example.test", "America/Santo_Domingo");
        var other = new Tenant("Otra empresa prueba", "coop-other-" + suffix, "other-" + suffix + "@example.test", "America/Santo_Domingo");
        var customer = new Customer(tenant.Id, "Afiliado", "Prueba", "member-" + suffix + "@example.test", "");
        var otherCustomer = new Customer(other.Id, "Otro", "Afiliado", "other-member-" + suffix + "@example.test", "");
        var beyond = new Customer(tenant.Id, "ZZZ target", suffix, "late-" + suffix + "@example.test", "");
        var creator = Guid.NewGuid(); var reviewer = Guid.NewGuid(); var reader = Guid.NewGuid();
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync(); db.Tenants.AddRange(tenant, other); await db.SaveChangesAsync();
            db.CurrentTenantId = tenant.Id; db.Customers.Add(customer);
            db.Customers.AddRange(Enumerable.Range(1, 260).Select(i => new Customer(tenant.Id, $"Cliente {i:000}", "Prueba", $"c{i}-{suffix}@example.test", "")));
            db.Customers.Add(beyond); await db.SaveChangesAsync();
            db.CurrentTenantId = other.Id; db.Customers.Add(otherCustomer); await db.SaveChangesAsync();
            var managerRole = NewRole(db, tenant.Id, TenantPermissions.CooperativeRead, TenantPermissions.CooperativeManage, TenantPermissions.CooperativeConfirm);
            var readerRole = NewRole(db, tenant.Id, TenantPermissions.CooperativeRead);
            var loanReviewRole = NewRole(db, tenant.Id, TenantPermissions.CooperativeRead, TenantPermissions.CooperativeManage, TenantPermissions.CooperativeConfirm, TenantPermissions.CooperativeLoanReview);
            foreach (var (id, roleId) in new[] { (creator, managerRole), (reviewer, loanReviewRole), (reader, readerRole) })
            {
                db.Users.Add(new ApplicationUser { Id = id, TenantId = tenant.Id, UserName = id + "@example.test", NormalizedUserName = (id + "@example.test").ToUpperInvariant(), Email = id + "@example.test", EmailConfirmed = true });
                db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = id, RoleId = roleId });
            }
            await db.SaveChangesAsync();
        }
        var factory = new Factory(options); var scope = new Scope(tenant.Id, creator); var protector = new EphemeralDataProtectionProvider();
        var service = new OJunnySyS.Application.Services.CooperativeService(new EfCooperativeRepository(factory, scope, new Guard(), protector));
        var firstPage = await service.LookupAsync("customers");
        Assert.AreEqual(25, firstPage.Items.Count); Assert.IsFalse(firstPage.Items.Any(x => x.Id == beyond.Id));
        Assert.IsTrue((await service.LookupAsync("customers", null, 11)).Items.Any(x => x.Id == beyond.Id));
        Assert.AreEqual(beyond.Id, (await service.LookupAsync("customers", "ZZZ target")).Items.Single().Id);
        var selectedLookup = await service.LookupAsync("customers", "NO-MATCH", 1, beyond.Id);
        Assert.AreEqual(0, selectedLookup.Items.Count); Assert.AreEqual(beyond.Id, selectedLookup.Selected?.Id);
        var beyondMember = await service.AddMemberAsync(new(beyond.Id, "AF-LATE", null, null));
        Assert.AreEqual(beyondMember, (await service.LoadAsync("AF-LATE")).Members.Single().Id);
        Assert.AreEqual(beyondMember, (await service.LookupAsync("members", "AF-LATE")).Items.Single().Id);
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.LookupAsync("customers", null, 0));
        var member = await service.AddMemberAsync(new(customer.Id, "AF-1", null, null));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.AddMemberAsync(new(otherCustomer.Id, "FOREIGN", null, null)));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.AddMemberAsync(new(customer.Id, "AF-2", null, null)));
        var account = await service.AddAccountAsync(new(member, "AH-1", "DOP"));
        var bankId = await service.AddBankAccountAsync(new(member, "Banco de prueba", "1234-5678"));
        var board = await service.LoadAsync(); Assert.AreEqual("•••• 5678", board.BankAccounts.Single(x => x.Id == bankId).MaskedNumber);
        await using (var db = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            var bank = await db.CooperativeMemberBankAccounts.SingleAsync(x => x.Id == bankId);
            Assert.AreNotEqual("12345678", bank.ProtectedNumber); Assert.IsFalse(bank.ProtectedNumber.Contains("12345678", StringComparison.Ordinal));
            Assert.IsFalse((await db.TenantAuditEvents.Where(x => x.EntityId == bankId).Select(x => x.ChangedValuesJson).SingleAsync())?.Contains("12345678", StringComparison.Ordinal) ?? false);
        }
        var depositRequest = new CreateCooperativeMovementRequest(account, Guid.NewGuid(), CooperativeMovementKind.Deposit, 100m, new DateOnly(2026,12,28), "Soporte A");
        var deposit = await service.DraftMovementAsync(depositRequest); Assert.AreEqual(deposit, await service.DraftMovementAsync(depositRequest));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.DraftMovementAsync(depositRequest with { Amount = 99m }));
        Assert.AreEqual(0m, (await service.LoadAsync()).Accounts.Single().Balance);
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.ConfirmMovementAsync(deposit, new(0,0)));
        scope.UserId = reader;
        Assert.IsFalse((await service.LoadAsync()).CanManage);
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.DraftMovementAsync(depositRequest with { RequestId = Guid.NewGuid() }));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.ConfirmMovementAsync(deposit, new(0,0)));
        scope.UserId = reviewer; await service.ConfirmMovementAsync(deposit, new(0,0));
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => service.ConfirmMovementAsync(deposit, new(0,0)));
        scope.UserId = creator;
        var withdrawal = await service.DraftMovementAsync(new(account, Guid.NewGuid(), CooperativeMovementKind.Withdrawal, 80m, new DateOnly(2026,12,28), "Soporte B"));
        var withdrawal2 = await service.DraftMovementAsync(new(account, Guid.NewGuid(), CooperativeMovementKind.Withdrawal, 80m, new DateOnly(2026,12,28), "Soporte C"));
        scope.UserId = reviewer;
        var results = await Task.WhenAll(TryConfirm(service, withdrawal, 1), TryConfirm(service, withdrawal2, 1));
        Assert.AreEqual(1, results.Count(x => x)); Assert.AreEqual(20m, (await service.LoadAsync()).Accounts.Single().Balance);
        var remaining = results[0] ? withdrawal2 : withdrawal;
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.ConfirmMovementAsync(remaining, new(0,2)));
        var statement = await service.StatementAsync(account); Assert.AreEqual(2, statement.Entries.Count); Assert.AreEqual(20m, statement.Account.Balance);
        scope.UserId = creator;
        var loanRequest = new CreateCooperativeLoanRequest(member, Guid.NewGuid(), 1000m, "DOP", "Solicitud de prueba");
        var loan = await service.DraftLoanAsync(loanRequest); Assert.AreEqual(loan, await service.DraftLoanAsync(loanRequest));
        await service.SubmitLoanAsync(loan, 0); Assert.AreEqual(CooperativeLoanStatus.Submitted, (await service.LoadAsync()).Loans.Single().Status);
        Assert.IsFalse((await service.LoadAsync()).CanReviewLoan);
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.ReviewLoanAsync(loan, new(true, "Motivo", "Soporte", 1)));
        scope.UserId = reviewer;
        Assert.IsTrue((await service.LoadAsync()).CanReviewLoan);
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.ReviewLoanAsync(loan, new(null, "Motivo", "Soporte", 1)));
        await service.ReviewLoanAsync(loan, new(true, "Revisión documental", "DOC-QA", 1));
        var reviewed = (await service.LoadAsync()).Loans.Single();
        Assert.AreEqual(CooperativeLoanStatus.ReviewedFavorable, reviewed.Status);
        Assert.AreEqual(reviewer, reviewed.ReviewedBy); Assert.IsNotNull(reviewed.ReviewedAtUtc);
        Assert.AreEqual("DOC-QA", reviewed.ReviewEvidence);
        Assert.AreEqual(1000m, reviewed.Principal);
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => service.ReviewLoanAsync(loan, new(false, "Otro", "DOC-2", 1)));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.ReviewLoanAsync(loan, new(false, "Otro", "DOC-2", 2)));
        scope.UserId = creator;
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.CancelLoanAsync(loan, 2));
        Assert.AreEqual(20m, (await service.StatementAsync(account)).Account.Balance);
        await using (var audit = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
            Assert.IsTrue(await audit.TenantAuditEvents.AnyAsync(x => x.EntityId == loan && x.ActorUserId == reviewer));
        scope.UserId = creator;
        var blocked = await service.DraftMovementAsync(new(account, Guid.NewGuid(), CooperativeMovementKind.Deposit, 10, new DateOnly(2026,12,28), "Revalidación pendiente"));
        scope.UserId = reviewer;
        await using (var blocker = new StoreDbContext(options))
        {
            await using var tx = await blocker.Database.BeginTransactionAsync();
            _ = await blocker.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenant.Id} FOR UPDATE").SingleAsync();
            observer.Arm();
            var confirmation = service.ConfirmMovementAsync(blocked, new(0, 2));
            await observer.Reached.WaitAsync(TimeSpan.FromSeconds(60));
            observer.Disarm();
            await using (var revoke = new StoreDbContext(options))
            {
                revoke.UserRoles.RemoveRange(await revoke.UserRoles.Where(x => x.UserId == reviewer).ToArrayAsync()); await revoke.SaveChangesAsync();
            }
            await tx.CommitAsync();
            await Assert.ThrowsExactlyAsync<DomainException>(() => confirmation);
        }
        scope.UserId = creator;
        Assert.AreEqual(20m, (await service.StatementAsync(account)).Account.Balance);
        await using (var db = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            Assert.AreEqual(CooperativeDocumentStatus.Draft, (await db.CooperativeMovements.SingleAsync(x => x.Id == blocked)).Status);
            Assert.AreEqual(0, await db.JournalEntries.CountAsync());
            Assert.IsTrue(await db.TenantAuditEvents.AnyAsync(x => x.EntityId == deposit));
            var roleId = await db.UserRoles.Where(x => x.UserId == creator).Select(x => x.RoleId).SingleAsync();
            db.UserRoles.RemoveRange(await db.UserRoles.Where(x => x.UserId == creator && x.RoleId == roleId).ToArrayAsync()); await db.SaveChangesAsync();
        }
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.LoadAsync());
        scope.TenantId = other.Id; scope.UserId = reviewer;
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.StatementAsync(account));
        await using (var db = new StoreDbContext(options) { CurrentTenantId = other.Id }) Assert.AreEqual(0, await db.CooperativeAccounts.CountAsync());
    }
    private static Guid NewRole(StoreDbContext db, Guid tenantId, params string[] permissions)
    {
        var role = new IdentityRole<Guid> { Id = Guid.NewGuid() };
        role.Name = TenantRoleIdentity.CustomRoleName(tenantId, role.Id);
        role.NormalizedName = role.Name.ToUpperInvariant();
        db.Roles.Add(role);
        foreach (var permission in permissions)
            db.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = role.Id, ClaimType = TenantPermissions.ClaimType, ClaimValue = permission });
        return role.Id;
    }

    private static async Task<bool> TryConfirm(OJunnySyS.Application.Services.CooperativeService service, Guid id, long revision)
    {
        try { await service.ConfirmMovementAsync(id, new(0,revision)); return true; }
        catch (ConcurrencyConflictException) { return false; }
    }
    private sealed class Factory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(CreateDbContext());
    }
    private sealed class Scope(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid TenantId { get; set; } = tenantId; public Guid UserId { get; set; } = userId;
        public Guid? CurrentTenantId => TenantId; public Guid? CurrentUserId => UserId;
        public Guid GetRequiredTenantId() => TenantId; public void SetTenantId(Guid? id) => TenantId = id ?? Guid.Empty;
    }
    private sealed class TenantLockObserver : DbCommandInterceptor
    {
        private TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _armed;
        public Task Reached => _reached.Task;
        public void Arm() { _reached = new(TaskCreationOptions.RunContinuationsAsynchronously); _armed = true; }
        public void Disarm() => _armed = false;
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (_armed && command.CommandText.Contains("Tenants", StringComparison.Ordinal) && command.CommandText.Contains("FOR UPDATE", StringComparison.Ordinal)) _reached.TrySetResult();
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
    private sealed class Guard : ITenantAccessGuard
    {
        public Task EnsureCanOperateAsync(Guid tenantId, Guid? userId, CancellationToken ct = default) => Task.CompletedTask;
    }
}
