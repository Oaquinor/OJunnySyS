using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Cooperatives;
using OJunnySyS.Infrastructure.Identity;
namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfCooperativeRepository(IDbContextFactory<StoreDbContext> factory, ITenantContext scope,
    ITenantAccessGuard guard, IDataProtectionProvider protection) : ICooperativeRepository
{
    private static Guid Tenant(StoreDbContext db) => db.CurrentTenantId!.Value;
    private static Guid Actor(StoreDbContext db) => db.CurrentUserId!.Value;
    private Task<bool> AllowedAsync(StoreDbContext db, string permission, CancellationToken ct) =>
        TenantPermissionQueries.UsersWithPermission(db, Tenant(db), permission, DateTimeOffset.UtcNow).AnyAsync(x => x.Id == Actor(db), ct);
    private async Task<StoreDbContext> OpenAsync(string? permission, CancellationToken ct)
    {
        var db = await factory.CreateDbContextAsync(ct);
        try
        {
            var tenantId = scope.GetRequiredTenantId();
            var actorId = scope.CurrentUserId is { } id && id != Guid.Empty ? id : throw new DomainException("Inicia sesión para continuar.");
            db.CurrentTenantId = tenantId; db.CurrentUserId = actorId;
            await guard.EnsureCanOperateAsync(tenantId, actorId, ct);
            if (!await AllowedAsync(db, TenantPermissions.CooperativeRead, ct) ||
                permission is not null && !await AllowedAsync(db, permission, ct))
                throw new DomainException("No tienes acceso vigente a esta operación de Cooperativas.");
            return db;
        }
        catch { await db.DisposeAsync(); throw; }
    }
    public async Task<CooperativeBoard> LoadAsync(string? search = null, int page = 1, CancellationToken ct = default)
    {
        var term = SearchTerm(search); var skip = PageOffset(page, 100);
        await using var db = await OpenAsync(null, ct);
        var members = await (from member in db.CooperativeMembers.AsNoTracking()
            join customer in db.Customers.AsNoTracking() on member.CustomerId equals customer.Id
            where term == "" || member.Code.Contains(term) || customer.FirstName.Contains(term) || customer.LastName.Contains(term)
            orderby member.Code, member.Id select new CooperativeMemberDto(member.Id, member.CustomerId, member.Code,
                customer.FirstName + " " + customer.LastName, member.Employer, member.CostCenterId)).Skip(skip).Take(101).ToArrayAsync(ct);
        var accounts = await (from account in db.CooperativeAccounts.AsNoTracking()
            join member in db.CooperativeMembers on account.MemberId equals member.Id
            join customer in db.Customers on member.CustomerId equals customer.Id
            where term == "" || account.Code.Contains(term) || member.Code.Contains(term) || customer.FirstName.Contains(term) || customer.LastName.Contains(term)
            orderby account.Code, account.Id select new CooperativeAccountDto(account.Id, account.MemberId, account.Code, account.Currency, account.Balance, account.Revision, member.Code + " · " + customer.FirstName + " " + customer.LastName)).Skip(skip).Take(101).ToArrayAsync(ct);
        var movements = await (from movement in db.CooperativeMovements.AsNoTracking()
            join account in db.CooperativeAccounts on movement.AccountId equals account.Id
            where term == "" || movement.Reference.Contains(term) || account.Code.Contains(term)
            orderby movement.CreatedAtUtc descending, movement.Id
            select Movement(movement, account.Code, account.Currency)).Skip(skip).Take(101).ToArrayAsync(ct);
        var loans = await (from loan in db.CooperativeLoanRequests.AsNoTracking()
            join member in db.CooperativeMembers on loan.MemberId equals member.Id
            join customer in db.Customers on member.CustomerId equals customer.Id
            where term == "" || loan.Purpose.Contains(term) || member.Code.Contains(term) || customer.FirstName.Contains(term) || customer.LastName.Contains(term)
            orderby loan.CreatedAtUtc descending, loan.Id
            select new CooperativeLoanDto(loan.Id, loan.MemberId, loan.Principal, loan.Currency, loan.Purpose, loan.Status, loan.Revision,
                member.Code + " · " + customer.FirstName + " " + customer.LastName, loan.CreatedBy, loan.ReviewedBy, loan.ReviewedAtUtc, loan.ReviewReason, loan.ReviewEvidence, db.Users.Where(u => u.TenantId == db.CurrentTenantId && u.Id == loan.ReviewedBy).Select(u => u.DisplayName).FirstOrDefault())).Skip(skip).Take(101).ToArrayAsync(ct);
        var banks = await (from bank in db.CooperativeMemberBankAccounts.AsNoTracking()
            join member in db.CooperativeMembers on bank.MemberId equals member.Id
            join customer in db.Customers on member.CustomerId equals customer.Id
            where term == "" || bank.Bank.Contains(term) || member.Code.Contains(term) || customer.FirstName.Contains(term) || customer.LastName.Contains(term)
            orderby bank.Bank, bank.Id
            select new CooperativeBankAccountDto(bank.Id, bank.MemberId, bank.Bank, "•••• " + bank.LastFour,
                member.Code + " · " + customer.FirstName + " " + customer.LastName)).Skip(skip).Take(101).ToArrayAsync(ct);
        return new(members.Take(100).ToArray(), accounts.Take(100).ToArray(), movements.Take(100).ToArray(), loans.Take(100).ToArray(), banks.Take(100).ToArray(),
            await AllowedAsync(db, TenantPermissions.CooperativeManage, ct), await AllowedAsync(db, TenantPermissions.CooperativeConfirm, ct), page,
            members.Length > 100, accounts.Length > 100 || banks.Length > 100, movements.Length > 100, loans.Length > 100, await AllowedAsync(db, TenantPermissions.CooperativeLoanReview, ct), Actor(db));
    }
    public async Task<CooperativeOptionPage> LookupAsync(string kind, string? search = null, int page = 1, Guid? selectedId = null, CancellationToken ct = default)
    {
        var term = SearchTerm(search); var skip = PageOffset(page, 25);
        await using var db = await OpenAsync(TenantPermissions.CooperativeManage, ct);
        // Filter and order SQL-translatable scalar projections, then materialize the DTO.
        var query = kind switch
        {
            "customers" => db.Customers.Where(x => x.IsActive).Select(x => new { Id = x.Id, Name = x.FirstName + " " + x.LastName }),
            "members" => from member in db.CooperativeMembers join customer in db.Customers on member.CustomerId equals customer.Id
                where customer.IsActive select new { Id = member.Id, Name = member.Code + " · " + customer.FirstName + " " + customer.LastName },
            "accounts" => from account in db.CooperativeAccounts join member in db.CooperativeMembers on account.MemberId equals member.Id
                join customer in db.Customers on member.CustomerId equals customer.Id where customer.IsActive
                select new { Id = account.Id, Name = account.Code + " · " + account.Currency + " · " + member.Code + " · " + customer.FirstName + " " + customer.LastName },
            "cost-centers" => db.CostCenters.Where(x => x.IsActive).Select(x => new { Id = x.Id, Name = x.Code + " · " + x.Name }),
            _ => throw new DomainException("El tipo de búsqueda no es válido.")
        };
        var selected = selectedId is { } id && id != Guid.Empty
            ? await query.Where(x => x.Id == id).Select(x => new CooperativeOption(x.Id, x.Name)).SingleOrDefaultAsync(ct) : null;
        if (term != "") query = query.Where(x => x.Name.Contains(term));
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Name).ThenBy(x => x.Id).Skip(skip).Take(25)
            .Select(x => new CooperativeOption(x.Id, x.Name)).ToArrayAsync(ct);
        return new(items, page, total, selected);
    }
    private static string SearchTerm(string? search)
    {
        var term = search?.Trim() ?? "";
        if (term.Length > 100) throw new DomainException("La búsqueda admite hasta 100 caracteres.");
        return term;
    }
    private static int PageOffset(int page, int size)
    {
        if (page < 1 || page > int.MaxValue / size) throw new DomainException("La página solicitada no es válida.");
        return (page - 1) * size;
    }
    public async Task<Guid> AddMemberAsync(CreateCooperativeMemberRequest request, CancellationToken ct = default)
    {
        await using var db = await OpenAsync(TenantPermissions.CooperativeManage, ct);
        if (!await db.Customers.AnyAsync(x => x.Id == request.CustomerId && x.IsActive, ct)) throw new DomainException("El cliente no existe o está inactivo en esta empresa.");
        if (request.CostCenterId is { } center && !await db.CostCenters.AnyAsync(x => x.Id == center && x.IsActive, ct)) throw new DomainException("El centro de costo no existe o está inactivo en esta empresa.");
        var member = new CooperativeMember(Tenant(db), request.CustomerId, request.Code, request.Employer, request.CostCenterId);
        db.CooperativeMembers.Add(member); await SaveAsync(db, ct); return member.Id;
    }
    public async Task<Guid> AddAccountAsync(CreateCooperativeAccountRequest request, CancellationToken ct = default)
    {
        await using var db = await OpenAsync(TenantPermissions.CooperativeManage, ct);
        await RequireMemberAsync(db, request.MemberId, ct);
        var account = new CooperativeAccount(Tenant(db), request.MemberId, request.Code, request.Currency);
        db.CooperativeAccounts.Add(account); await SaveAsync(db, ct); return account.Id;
    }
    public async Task<Guid> AddBankAccountAsync(CreateCooperativeBankAccountRequest request, CancellationToken ct = default)
    {
        await using var db = await OpenAsync(TenantPermissions.CooperativeManage, ct);
        await RequireMemberAsync(db, request.MemberId, ct);
        var number = CooperativeRules.Text(request.AccountNumber, 50, "la cuenta bancaria").Replace(" ", "").Replace("-", "");
        if (number.Length < 4 || number.Any(c => !char.IsAsciiLetterOrDigit(c))) throw new DomainException("La cuenta debe contener entre 4 y 50 letras o dígitos.");
        var protector = protection.CreateProtector("OJunnySyS.Cooperative.BankAccount.v1", Tenant(db).ToString("N"));
        var entity = new CooperativeMemberBankAccount(Tenant(db), request.MemberId, request.Bank, protector.Protect(number), number[^4..]);
        db.CooperativeMemberBankAccounts.Add(entity); await SaveAsync(db, ct); return entity.Id;
    }
    public async Task<Guid> DraftMovementAsync(CreateCooperativeMovementRequest request, CancellationToken ct = default)
    {
        await using var db = await OpenAsync(TenantPermissions.CooperativeManage, ct);
        var entity = new CooperativeMovement(Tenant(db), request.AccountId, request.RequestId, request.Kind, request.Amount, request.OccurredOn, request.Reference, Actor(db));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockTenantAsync(db, ct);
        var sourceAccount = await db.CooperativeAccounts.SingleOrDefaultAsync(x => x.Id == request.AccountId, ct) ?? throw new DomainException("La cuenta no existe en esta empresa.");
        await RequireMemberAsync(db, sourceAccount.MemberId, ct);
        var existing = await db.CooperativeMovements.SingleOrDefaultAsync(x => x.RequestId == request.RequestId, ct);
        if (existing is not null)
        {
            if (existing.AccountId != entity.AccountId || existing.Kind != entity.Kind || existing.Amount != entity.Amount || existing.OccurredOn != entity.OccurredOn || existing.Reference != entity.Reference || existing.CreatedBy != Actor(db))
                throw new DomainException("El identificador de solicitud ya fue usado para otra operación.");
            return existing.Id;
        }
        db.CooperativeMovements.Add(entity); await SaveAsync(db, ct); await tx.CommitAsync(ct); return entity.Id;
    }
    public async Task ConfirmMovementAsync(Guid id, ConfirmCooperativeMovementRequest request, CancellationToken ct = default)
    {
        await using var db = await OpenAsync(TenantPermissions.CooperativeConfirm, ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        await LockTenantAsync(db, ct);
        await guard.EnsureCanOperateAsync(Tenant(db), Actor(db), ct);
        if (!await AllowedAsync(db, TenantPermissions.CooperativeRead, ct) || !await AllowedAsync(db, TenantPermissions.CooperativeConfirm, ct))
            throw new DomainException("Tu autorización para confirmar ya no está vigente.");
        var movement = await db.CooperativeMovements.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new DomainException("El movimiento no existe en esta empresa.");
        var account = await db.CooperativeAccounts.SingleAsync(x => x.Id == movement.AccountId, ct);
        await RequireMemberAsync(db, account.MemberId, ct);
        account.Apply(movement, Actor(db), request.ExpectedAccountRevision, request.ExpectedRevision, DateTimeOffset.UtcNow);
        await SaveAsync(db, ct); await tx.CommitAsync(ct);
    }
    public async Task CancelMovementAsync(Guid id, long revision, CancellationToken ct = default)
    {
        await using var db = await OpenAsync(TenantPermissions.CooperativeManage, ct);
        var movement = await db.CooperativeMovements.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new DomainException("El movimiento no existe en esta empresa.");
        movement.Cancel(revision); await SaveAsync(db, ct);
    }
    public async Task<Guid> DraftLoanAsync(CreateCooperativeLoanRequest request, CancellationToken ct = default)
    {
        await using var db = await OpenAsync(TenantPermissions.CooperativeManage, ct);
        var entity = new CooperativeLoanRequest(Tenant(db), request.MemberId, request.RequestId, request.Principal, request.Currency, request.Purpose, Actor(db));
        await using var tx = await db.Database.BeginTransactionAsync(ct); await LockTenantAsync(db, ct);
        await RequireMemberAsync(db, request.MemberId, ct);
        var old = await db.CooperativeLoanRequests.SingleOrDefaultAsync(x => x.RequestId == request.RequestId, ct);
        if (old is not null)
        {
            if (old.MemberId != entity.MemberId || old.Principal != entity.Principal || old.Currency != entity.Currency || old.Purpose != entity.Purpose || old.CreatedBy != Actor(db)) throw new DomainException("El identificador de solicitud ya fue usado para otra solicitud.");
            return old.Id;
        }
        db.CooperativeLoanRequests.Add(entity); await SaveAsync(db, ct); await tx.CommitAsync(ct); return entity.Id;
    }
    public Task SubmitLoanAsync(Guid id, long revision, CancellationToken ct = default) => ChangeLoanAsync(id, revision, false, ct);
    public Task CancelLoanAsync(Guid id, long revision, CancellationToken ct = default) => ChangeLoanAsync(id, revision, true, ct);
    public async Task ReviewLoanAsync(Guid id, ReviewCooperativeLoanRequest request, CancellationToken ct = default)
    {
        if (request.Favorable is not { } favorable) throw new DomainException("Selecciona un dictamen favorable o no favorable.");
        await using var db = await OpenAsync(TenantPermissions.CooperativeLoanReview, ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        await LockTenantAsync(db, ct);
        await guard.EnsureCanOperateAsync(Tenant(db), Actor(db), ct);
        if (!await AllowedAsync(db, TenantPermissions.CooperativeRead, ct) || !await AllowedAsync(db, TenantPermissions.CooperativeLoanReview, ct))
            throw new DomainException("Tu autorización para dictaminar ya no está vigente.");
        var loan = await db.CooperativeLoanRequests.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new DomainException("La solicitud no existe en esta empresa.");
        await RequireMemberAsync(db, loan.MemberId, ct);
        loan.Review(Actor(db), favorable, request.Reason, request.Evidence, request.ExpectedRevision, DateTimeOffset.UtcNow);
        await SaveAsync(db, ct); await tx.CommitAsync(ct);
    }
    private async Task ChangeLoanAsync(Guid id, long revision, bool cancel, CancellationToken ct)
    {
        await using var db = await OpenAsync(TenantPermissions.CooperativeManage, ct);
        var loan = await db.CooperativeLoanRequests.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new DomainException("La solicitud no existe en esta empresa.");
        if (cancel) loan.Cancel(revision); else loan.Submit(revision);
        await SaveAsync(db, ct);
    }
    public async Task<CooperativeStatement> StatementAsync(Guid accountId, CancellationToken ct = default)
    {
        await using var db = await OpenAsync(null, ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var account = await db.CooperativeAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId, ct) ?? throw new DomainException("La cuenta no existe en esta empresa.");
        var entries = await db.CooperativeMovements.AsNoTracking().Where(x => x.AccountId == accountId && x.Status == CooperativeDocumentStatus.Confirmed).OrderBy(x => x.ConfirmedAtUtc).ThenBy(x => x.Id).Select(x => Movement(x, account.Code, account.Currency)).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(new(account.Id, account.MemberId, account.Code, account.Currency, account.Balance, account.Revision), entries);
    }
    private static async Task RequireMemberAsync(StoreDbContext db, Guid id, CancellationToken ct)
    {
        if (!await (from m in db.CooperativeMembers join c in db.Customers on m.CustomerId equals c.Id where m.Id == id && c.IsActive select m.Id).AnyAsync(ct)) throw new DomainException("El afiliado no existe o su cliente está inactivo.");
    }
    private async Task LockTenantAsync(StoreDbContext db, CancellationToken ct) =>
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {Tenant(db)} FOR UPDATE").SingleAsync(ct);
    private static CooperativeMovementDto Movement(CooperativeMovement x, string accountCode, string currency) => new(x.Id, x.AccountId, x.Kind, x.Amount, x.OccurredOn, x.Reference, x.Status, x.CreatedBy, x.ConfirmedBy, x.ConfirmedAtUtc, x.Revision, accountCode, currency);
    private static async Task SaveAsync(StoreDbContext db, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El registro cambió en otra sesión. Actualiza y vuelve a intentarlo."); }
        catch (DbUpdateException ex) when (ex.InnerException is MySql.Data.MySqlClient.MySqlException { Number: 1062 }) { throw new DomainException("El código o cliente ya está registrado. Actualiza el listado."); }
    }
}
