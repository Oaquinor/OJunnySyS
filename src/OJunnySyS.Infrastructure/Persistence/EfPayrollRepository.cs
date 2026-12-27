using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.HumanResources;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfPayrollRepository(IDbContextFactory<StoreDbContext> factory, ITenantContext scope,
    ITenantAccessGuard guard, IBusinessClock clock) : IPayrollRepository
{
    private Guid Tenant => scope.GetRequiredTenantId();
    private Guid Actor => scope.CurrentUserId ?? throw new DomainException("Inicia sesión.");
    private Task<bool> Allowed(StoreDbContext db, string permission) =>
        TenantPermissionQueries.UsersWithPermission(db, Tenant, permission, clock.UtcNow).AnyAsync(u => u.Id == Actor);

    private async Task Authorize(StoreDbContext db)
    {
        db.CurrentTenantId = Tenant;
        db.CurrentUserId = Actor;
        await guard.EnsureCanOperateAsync(Tenant, Actor, default);
        if (!await Allowed(db, TenantPermissions.PayrollManage))
            throw new DomainException("No tienes acceso a nómina.");
    }

    public async Task<PayrollBoard> LoadAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        await Authorize(db);
        return new(await db.PayrollEmployees.AsNoTracking().OrderBy(e => e.Name).ToListAsync(),
            await db.PayrollAccruals.AsNoTracking().Include(p => p.Adjustments).OrderByDescending(p => p.CreatedAtUtc).Take(100).ToListAsync(),
            await Allowed(db, TenantPermissions.PayrollPost));
    }

    public async Task AddEmployeeAsync(string code, string name, decimal rate)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Authorize(db);
        var employee = new PayrollEmployee(Tenant, code, name, rate);
        if (await db.PayrollEmployees.AnyAsync(e => e.Code == employee.Code))
            throw new DomainException("El código de empleado ya existe.");
        db.PayrollEmployees.Add(employee);
        await db.SaveChangesAsync();
    }

    public async Task CalculateAsync(Guid employee, DateOnly from, DateOnly to, int days, decimal bonus, decimal deduction, IReadOnlyCollection<PayrollAdjustmentInput>? adjustments = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Authorize(db);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var person = await db.PayrollEmployees.FromSqlInterpolated(
            $"SELECT * FROM PayrollEmployees WHERE TenantId={Tenant} AND Id={employee} FOR UPDATE").SingleOrDefaultAsync()
            ?? throw new DomainException("Selecciona un empleado de la empresa.");
        if (await db.PayrollAccruals.AnyAsync(p => p.EmployeeId == employee && p.StartsOn <= to && p.EndsOn >= from))
            throw new DomainException("Ya existe un período coincidente para este empleado.");
        var period = new PayrollAccrual(person, from, to, days, bonus, deduction, Actor);
        foreach (var adjustment in adjustments ?? Array.Empty<PayrollAdjustmentInput>())
            period.AddAdjustment(adjustment.Type, adjustment.Description, adjustment.Amount);
        db.PayrollAccruals.Add(period);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task ReviseAsync(Guid id, string expectedToken, DateOnly from, DateOnly to, int days, decimal bonus, decimal deduction,
        IReadOnlyCollection<PayrollAdjustmentInput>? adjustments = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Authorize(db);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var employeeId = await db.PayrollAccruals.Where(p => p.Id == id).Select(p => (Guid?)p.EmployeeId).SingleOrDefaultAsync()
            ?? throw new DomainException("No se encontró el período.");
        var person = await db.PayrollEmployees.FromSqlInterpolated(
            $"SELECT * FROM PayrollEmployees WHERE TenantId={Tenant} AND Id={employeeId} FOR UPDATE").SingleOrDefaultAsync()
            ?? throw new DomainException("No se encontró el empleado.");
        var period = await db.PayrollAccruals.FromSqlInterpolated(
            $"SELECT * FROM PayrollAccruals WHERE TenantId={Tenant} AND Id={id} FOR UPDATE").SingleOrDefaultAsync()
            ?? throw new DomainException("No se encontró el período.");
        await db.Entry(period).Collection(p => p.Adjustments).LoadAsync();
        period.RequireDraft(expectedToken);
        if (await db.PayrollAccruals.AnyAsync(p => p.EmployeeId == employeeId && p.Id != id && p.StartsOn <= to && p.EndsOn >= from))
            throw new DomainException("Ya existe un período coincidente para este empleado.");
        var candidate = new PayrollAccrual(person, from, to, days, bonus, deduction, Actor);
        foreach (var adjustment in adjustments ?? Array.Empty<PayrollAdjustmentInput>())
            candidate.AddAdjustment(adjustment.Type, adjustment.Description, adjustment.Amount);
        var originals = period.Adjustments.ToArray();
        period.ReplaceDraft(candidate, expectedToken);
        db.PayrollAdjustments.RemoveRange(originals);
        db.PayrollAdjustments.AddRange(period.Adjustments);
        db.TenantAuditEvents.Add(new TenantAuditEvent(Tenant, Actor, null, AuditAction.Updated, "Nómina",
            "Nómina", nameof(PayrollAccrual), id, clock.UtcNow, "Succeeded", null, "PayrollDraftRevised",
            null, null, null));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public Task ReviewAsync(Guid id, string expectedToken) => AdvanceAsync(id, false, expectedToken);
    public Task PostAsync(Guid id) => AdvanceAsync(id, true);

    private async Task AdvanceAsync(Guid id, bool post, string? expectedToken = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Authorize(db);
        if (post && !await Allowed(db, TenantPermissions.PayrollPost))
            throw new DomainException("No tienes permiso para contabilizar nómina.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var period = await db.PayrollAccruals.FromSqlInterpolated(
            $"SELECT * FROM PayrollAccruals WHERE TenantId={Tenant} AND Id={id} FOR UPDATE").SingleOrDefaultAsync()
            ?? throw new DomainException("No se encontró el período.");
        await db.Entry(period).Collection(p => p.Adjustments).LoadAsync();
        if (!post)
        {
            period.RequireDraft(expectedToken ?? "");
            period.Review(Actor, clock.UtcNow);
        }
        else
        {
            if (period.EndsOn > DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime))
                throw new DomainException("El período aún no ha terminado.");
            var accounts = await db.ChartAccounts.Where(a => a.IsActive &&
                (a.Code == "6100" || a.Code == "2400" || a.Code == "2410")).ToListAsync();
            JournalEntryLine Line(string code, AccountType type, decimal debit, decimal credit)
            {
                var account = accounts.SingleOrDefault(a => a.Code == code && a.Type == type && a.IsSystem)
                    ?? throw new DomainException($"Revisa la cuenta de nómina {code}.");
                return new(Tenant, account.Id, account.Code, account.Name, debit, credit, "Devengo de nómina");
            }
            var lines = new List<JournalEntryLine> {
                Line("6100", AccountType.Expense, period.Gross, 0),
                Line("2400", AccountType.Liability, 0, period.Net)
            };
            if (period.TotalDeduction > 0) lines.Add(Line("2410", AccountType.Liability, 0, period.TotalDeduction));
            var entry = new JournalEntry(Tenant, $"NOM-{id:N}", period.EndsOn,
                $"Nómina del {period.StartsOn:dd/MM/yyyy} al {period.EndsOn:dd/MM/yyyy}", Actor, lines, "PAYROLL", id);
            period.Post(entry.Id);
            db.JournalEntries.Add(entry);
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
