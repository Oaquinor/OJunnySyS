using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Education;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfTrainingService(IDbContextFactory<StoreDbContext> factory, ITenantContext scope,
    ITenantAccessGuard guard, IBusinessClock clock) : ITrainingService
{
    private Guid Tenant => scope.GetRequiredTenantId();
    private Guid Actor => scope.CurrentUserId ?? throw new DomainException("Inicia sesión.");
    private DateOnly Today => DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);

    private async Task Check(StoreDbContext db)
    {
        db.CurrentTenantId = Tenant;
        db.CurrentUserId = Actor;
        await guard.EnsureCanOperateAsync(Tenant, Actor, default);
        if (!await TenantPermissionQueries.UsersWithPermission(db, Tenant, TenantPermissions.TrainingManage,
                clock.UtcNow).AnyAsync(x => x.Id == Actor))
            throw new DomainException("No tienes permiso para administrar capacitación.");
    }

    public async Task<TrainingBoard> LoadAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        await Check(db);
        return new(
            await db.TrainingCourses.AsNoTracking().OrderBy(c => c.Title).ToListAsync(),
            await db.TrainingCohorts.AsNoTracking().OrderByDescending(c => c.Start).ThenBy(c => c.Name).ToListAsync(),
            await db.Customers.AsNoTracking().OrderBy(c => c.FirstName)
                .Select(c => new TrainingCustomer(c.Id, c.FullName, c.IsActive)).ToListAsync(),
            await db.TrainingEnrollments.AsNoTracking().OrderBy(e => e.CreatedAtUtc).ToListAsync(), Today);
    }

    private static async Task SaveCatalog(StoreDbContext db)
    {
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is MySql.Data.MySqlClient.MySqlException { Number: 1062 })
        {
            throw new DomainException("Ya existe ese curso o grupo para el período indicado.");
        }
    }

    public async Task<Guid> AddCourseAsync(string title)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Check(db);
        var course = new TrainingCourse(Tenant, title);
        db.TrainingCourses.Add(course);
        await SaveCatalog(db);
        return course.Id;
    }

    public async Task<Guid> AddCohortAsync(Guid courseId, string name, DateOnly start, DateOnly end, int capacity)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Check(db);
        var course = await db.TrainingCourses.SingleOrDefaultAsync(c => c.Id == courseId)
            ?? throw new DomainException("Selecciona un curso de tu empresa.");
        if (end < Today) throw new DomainException("La fecha final no puede estar en el pasado.");
        var cohort = new TrainingCohort(course, name, start, end, capacity);
        db.TrainingCohorts.Add(cohort);
        await SaveCatalog(db);
        return cohort.Id;
    }

    public async Task<bool> EnrollAsync(Guid cohortId, Guid customerId, bool confirmed)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Check(db);
        if (!confirmed) throw new DomainException("Confirma la mayoría de edad.");
        // Serialize competing seats and read the latest committed roster after acquiring the lock.
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var cohort = await db.TrainingCohorts.FromSqlInterpolated(
            $"SELECT * FROM TrainingCohorts WHERE TenantId={Tenant} AND Id={cohortId} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Cohorte no disponible.");
        var roster = db.TrainingEnrollments.Where(e => e.CohortId == cohort.Id);
        if (await roster.AnyAsync(e => e.CustomerId == customerId)) return false;
        var person = await db.Customers.FromSqlInterpolated(
            $"SELECT * FROM Customers WHERE TenantId={Tenant} AND Id={customerId} AND IsActive=1 FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Selecciona un cliente activo de tu empresa.");
        db.TrainingEnrollments.Add(cohort.Enroll(person.Id, Actor, confirmed, await roster.CountAsync(), Today));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }
}
