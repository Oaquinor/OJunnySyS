using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfRecurringExpenseRepository(IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext, ITenantAccessGuard tenantAccess) : IRecurringExpenseRepository
{
    public async Task<IReadOnlyList<RecurringExpenseSchedule>> GetSchedulesAsync(CancellationToken ct = default)
    {
        var (tenant, user) = await EnsureAccessAsync(ct);
        await using var db = await CreateDbContextAsync(tenant, user, ct);
        return await db.RecurringExpenseSchedules.AsNoTracking().OrderBy(x => x.IsActive ? 0 : 1).ThenBy(x => x.NextDueOn).ThenBy(x => x.Name).Take(250).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<RecurringExpenseOccurrenceDto>> GetOccurrencesAsync(CancellationToken ct = default)
    {
        var (tenant, user) = await EnsureAccessAsync(ct);
        await using var db = await CreateDbContextAsync(tenant, user, ct);
        var rows = await db.RecurringExpenseOccurrences.AsNoTracking().Include(x => x.Schedule)
            .OrderBy(x => x.ResolvedAtUtc == null ? 0 : 1).ThenByDescending(x => x.DueOn).Take(250).ToArrayAsync(ct);
        return rows.Select(x => new RecurringExpenseOccurrenceDto(x.Id, x.ScheduleId, x.Schedule.Name, x.Schedule.Description,
            x.Schedule.Subtotal, x.Schedule.SupplierId, x.Schedule.TaxProfileId, x.Schedule.ExpenseAccountId,
            x.Schedule.PaymentMethodId, x.Schedule.CostCenterId, x.Schedule.Recurrence, x.DueOn, x.IsPending, x.Resolution, x.ExpenseId)).ToArray();
    }

    public async Task<RecurringExpenseSchedule> CreateAsync(CreateRecurringExpenseRequest request, CancellationToken ct = default)
    {
        var (tenant, user) = await EnsureAccessAsync(ct);
        await using var db = await CreateDbContextAsync(tenant, user, ct);
        await ValidateCatalogAsync(db, request.SupplierId, request.TaxProfileId, request.ExpenseAccountId, request.PaymentMethodId, request.CostCenterId, ct);
        var schedule = new RecurringExpenseSchedule(tenant, request.Name, request.Description, request.SupplierId,
            request.TaxProfileId, request.Subtotal, request.ExpenseAccountId, request.PaymentMethodId, request.CostCenterId,
            request.Recurrence, request.StartsOn, request.EndsOn);
        db.RecurringExpenseSchedules.Add(schedule);
        await db.SaveChangesAsync(ct);
        return schedule;
    }

    public async Task<RecurringExpenseSchedule> UpdateAsync(Guid scheduleId, CreateRecurringExpenseRequest request, long expectedRevision, CancellationToken ct = default)
    {
        var (tenant, user) = await EnsureAccessAsync(ct);
        await using var db = await CreateDbContextAsync(tenant, user, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenant} FOR UPDATE").SingleAsync(ct);
        var schedule = await db.RecurringExpenseSchedules.FromSqlInterpolated($"SELECT * FROM RecurringExpenseSchedules WHERE TenantId = {tenant} AND Id = {scheduleId} FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new DomainException("La programación no existe.");
        if (await db.RecurringExpenseOccurrences.AnyAsync(x => x.ScheduleId == scheduleId && x.ResolvedAtUtc == null, ct))
            throw new DomainException("Resuelve el vencimiento pendiente antes de editar esta programación.");
        await ValidateCatalogAsync(db, request.SupplierId, request.TaxProfileId, request.ExpenseAccountId, request.PaymentMethodId, request.CostCenterId, ct);
        schedule.Update(expectedRevision, request.Name, request.Description, request.SupplierId, request.TaxProfileId,
            request.Subtotal, request.ExpenseAccountId, request.PaymentMethodId, request.CostCenterId, request.Recurrence,
            request.StartsOn, request.EndsOn);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return schedule;
    }

    public async Task<IReadOnlyList<RecurringExpenseOccurrenceDto>> PrepareDueAsync(DateOnly today, CancellationToken ct = default)
    {
        var (tenant, user) = await EnsureAccessAsync(ct);
        await using var db = await CreateDbContextAsync(tenant, user, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenant} FOR UPDATE").SingleAsync(ct);
        var due = await db.RecurringExpenseSchedules.FromSqlInterpolated($"SELECT * FROM RecurringExpenseSchedules WHERE TenantId = {tenant} AND IsActive = 1 AND NextDueOn <= {today} FOR UPDATE").OrderBy(x => x.NextDueOn).Take(100).ToArrayAsync(ct);
        var result = new List<RecurringExpenseOccurrenceDto>();
        foreach (var schedule in due)
        {
            var occurrence = await db.RecurringExpenseOccurrences.SingleOrDefaultAsync(x => x.ScheduleId == schedule.Id && x.DueOn == schedule.NextDueOn, ct);
            if (occurrence is null)
            {
                occurrence = new RecurringExpenseOccurrence(tenant, schedule.Id, schedule.NextDueOn);
                db.RecurringExpenseOccurrences.Add(occurrence);
            }
            result.Add(new(occurrence.Id, schedule.Id, schedule.Name, schedule.Description, schedule.Subtotal,
                schedule.SupplierId, schedule.TaxProfileId, schedule.ExpenseAccountId, schedule.PaymentMethodId,
                schedule.CostCenterId, schedule.Recurrence, occurrence.DueOn, occurrence.IsPending, occurrence.Resolution, occurrence.ExpenseId));
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task SkipAsync(Guid occurrenceId, CancellationToken ct = default)
    {
        var (tenant, user) = await EnsureAccessAsync(ct);
        await using var db = await CreateDbContextAsync(tenant, user, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenant} FOR UPDATE").SingleAsync(ct);
        var occurrence = await db.RecurringExpenseOccurrences.FromSqlInterpolated($"SELECT * FROM RecurringExpenseOccurrences WHERE TenantId = {tenant} AND Id = {occurrenceId} FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new DomainException("El vencimiento recurrente no existe.");
        var schedule = await db.RecurringExpenseSchedules.FromSqlInterpolated($"SELECT * FROM RecurringExpenseSchedules WHERE TenantId = {tenant} AND Id = {occurrence.ScheduleId} FOR UPDATE").SingleAsync(ct);
        if (schedule.NextDueOn != occurrence.DueOn) throw new ConcurrencyConflictException("El calendario cambió. Actualiza la página.");
        occurrence.Resolve("skipped"); schedule.Advance();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task SetActiveAsync(Guid scheduleId, bool active, long expectedRevision, CancellationToken ct = default)
    {
        var (tenant, user) = await EnsureAccessAsync(ct);
        await using var db = await CreateDbContextAsync(tenant, user, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenant} FOR UPDATE").SingleAsync(ct);
        var schedule = await db.RecurringExpenseSchedules.FromSqlInterpolated($"SELECT * FROM RecurringExpenseSchedules WHERE TenantId = {tenant} AND Id = {scheduleId} FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new DomainException("La programación no existe.");
        schedule.SetActive(active, expectedRevision);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static async Task ValidateCatalogAsync(StoreDbContext db, Guid? supplierId, Guid? taxId, Guid accountId, Guid methodId, Guid? centerId, CancellationToken ct)
    {
        if (supplierId is { } supplier && !await db.Suppliers.AnyAsync(x => x.Id == supplier && x.IsActive, ct)) throw new DomainException("El proveedor no existe o está inactivo.");
        if (taxId is { } tax && !await db.TaxProfiles.AnyAsync(x => x.Id == tax && x.IsActive, ct)) throw new DomainException("El impuesto no existe o está inactivo.");
        if (!await db.ChartAccounts.AnyAsync(x => x.Id == accountId && x.IsActive && x.Type == AccountType.Expense, ct)) throw new DomainException("Selecciona una cuenta de gasto activa.");
        var method = await db.TenantPaymentMethods.SingleOrDefaultAsync(x => x.Id == methodId && x.IsActive, ct) ?? throw new DomainException("El medio de pago no existe o está inactivo.");
        if (method.LedgerAccountId is not { } ledger || !await db.ChartAccounts.AnyAsync(x => x.Id == ledger && x.IsActive && x.Type == AccountType.Asset && x.Code.StartsWith("10"), ct)) throw new DomainException("El medio de pago debe estar vinculado a una cuenta activa de caja o banco.");
        if (centerId is { } center && !await db.CostCenters.AnyAsync(x => x.Id == center && x.IsActive, ct)) throw new DomainException("El centro de costo no existe o está inactivo.");
    }
    private async Task<(Guid Tenant, Guid User)> EnsureAccessAsync(CancellationToken ct)
    {
        var tenant = tenantContext.GetRequiredTenantId(); var user = tenantContext.CurrentUserId ?? throw new TenantAccessException("Inicia sesión para administrar gastos recurrentes.");
        await tenantAccess.EnsureCanOperateAsync(tenant, user, ct); return (tenant, user);
    }
    private async Task<StoreDbContext> CreateDbContextAsync(Guid tenant, Guid user, CancellationToken ct)
    {
        var db = await contextFactory.CreateDbContextAsync(ct); db.CurrentTenantId = tenant; db.CurrentUserId = user; return db;
    }
}
