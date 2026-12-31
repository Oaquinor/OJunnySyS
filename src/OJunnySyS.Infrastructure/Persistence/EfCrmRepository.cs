using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Crm;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfCrmRepository(IDbContextFactory<StoreDbContext> contextFactory, ITenantContext tenantContext, ITenantAccessGuard tenantAccess, IBusinessClock clock) : ICrmRepository
{
    public async Task<IReadOnlyList<OpportunityDto>> GetOpportunitiesAsync(Guid? customerId = null, CancellationToken cancellationToken = default) =>
        (await GetOpportunitiesPageAsync(customerId, 1, 300, cancellationToken)).Items;

    public async Task<CrmOpportunityPageDto> GetOpportunitiesPageAsync(Guid? customerId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var query = from opportunity in db.Opportunities.AsNoTracking()
                      join customer in db.Customers.AsNoTracking() on opportunity.CustomerId equals customer.Id
                      select new { opportunity, customer };
        if (customerId is { } selectedCustomerId) query = query.Where(x => x.opportunity.CustomerId == selectedCustomerId);
        pageSize = Math.Clamp(pageSize, 1, 300);
        var total = await query.CountAsync(cancellationToken);
        var open = query.Where(x => x.opportunity.Stage != OpportunityStage.Won && x.opportunity.Stage != OpportunityStage.Lost);
        var openCount = await open.CountAsync(cancellationToken);
        var openValue = await open.SumAsync(x => (decimal?)x.opportunity.ExpectedValue, cancellationToken) ?? 0m;
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        var result = await query.OrderBy(x => x.opportunity.Stage).ThenBy(x => x.opportunity.ExpectedCloseDate).ThenByDescending(x => x.opportunity.CreatedAtUtc).ThenBy(x => x.opportunity.Id)
                      .Select(x => new OpportunityDto(x.opportunity.Id, x.opportunity.CustomerId, x.customer.FirstName + " " + x.customer.LastName,
                          x.opportunity.Title, x.opportunity.ExpectedValue, x.opportunity.ExpectedCloseDate, x.opportunity.Description,
                          x.opportunity.Stage, x.opportunity.CreatedAtUtc, x.opportunity.AssignedToUserId)).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new(await AddAssigneeNamesAsync(db, result, tenantContext.GetRequiredTenantId(), cancellationToken), total, openCount, openValue, page, pageSize);
    }

    public async Task<OpportunityDto> CreateOpportunityAsync(CreateOpportunityRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == request.CustomerId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El cliente seleccionado no existe o está inactivo.");
        var assigneeName = await ValidateAssigneeAsync(db, tenantId, request.AssignedToUserId, cancellationToken);
        var opportunity = new Opportunity(tenantId, customer.Id, request.Title, request.ExpectedValue, request.ExpectedCloseDate, request.Description, request.AssignedToUserId);
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync(cancellationToken);
        return Map(opportunity, customer.FullName, assigneeName);
    }

    public async Task<OpportunityDto> MoveOpportunityAsync(Guid id, OpportunityStage stage, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var opportunity = await db.Opportunities.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("La oportunidad no existe.");
        var customer = await db.Customers.SingleAsync(x => x.Id == opportunity.CustomerId, cancellationToken);
        opportunity.MoveTo(stage, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return Map(opportunity, customer.FullName, await GetAssigneeNameAsync(db, opportunity.AssignedToUserId, cancellationToken));
    }

    public async Task<OpportunityDto> UpdateOpportunityAsync(Guid id, UpdateOpportunityRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        var opportunity = await db.Opportunities.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("La oportunidad no existe.");
        var customer = await db.Customers.SingleAsync(x => x.Id == opportunity.CustomerId, cancellationToken);
        var assigneeName = await ValidateAssigneeAsync(db, tenantId, request.AssignedToUserId, cancellationToken);
        opportunity.UpdateDetails(request.Title, request.ExpectedValue, request.ExpectedCloseDate, request.Description, request.AssignedToUserId);
        await db.SaveChangesAsync(cancellationToken);
        return Map(opportunity, customer.FullName, assigneeName);
    }

    public async Task<IReadOnlyList<CrmActivityDto>> GetActivitiesAsync(Guid? customerId = null, bool openTasksOnly = false, CancellationToken cancellationToken = default) =>
        (await GetActivitiesPageAsync(customerId, openTasksOnly, 1, 300, cancellationToken)).Items;

    public Task<CrmActivityPageDto> GetActivitiesPageAsync(Guid? customerId, bool openTasksOnly, int page, int pageSize, CancellationToken cancellationToken = default) =>
        QueryActivitiesAsync(customerId, openTasksOnly, page, pageSize, null, cancellationToken);

    public Task<CrmActivityPageDto> GetAgendaPageAsync(CrmAgendaFilter filter, int page, int pageSize, CancellationToken cancellationToken = default) =>
        QueryActivitiesAsync(null, true, page, pageSize, filter, cancellationToken);

    private async Task<CrmActivityPageDto> QueryActivitiesAsync(Guid? customerId, bool openTasksOnly, int page, int pageSize, CrmAgendaFilter? agenda, CancellationToken cancellationToken)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var query = from activity in db.CrmActivities.AsNoTracking()
                    join customer in db.Customers.AsNoTracking() on activity.CustomerId equals customer.Id
                    select new { activity, customer };
        if (customerId is { } id) query = query.Where(x => x.activity.CustomerId == id);
        if (openTasksOnly) query = query.Where(x => x.activity.Kind == CrmActivityKind.Task && x.activity.CompletedAtUtc == null);
        if (agenda?.Unscheduled == true) query = query.Where(x => x.activity.DueAtUtc == null);
        if (agenda?.FromUtc is { } from) query = query.Where(x => x.activity.DueAtUtc >= from);
        if (agenda?.BeforeUtc is { } before) query = query.Where(x => x.activity.DueAtUtc < before);
        pageSize = Math.Clamp(pageSize, 1, 300);
        var total = await query.CountAsync(cancellationToken);
        var openTasks = openTasksOnly ? total : await query.CountAsync(x => x.activity.Kind == CrmActivityKind.Task && x.activity.CompletedAtUtc == null, cancellationToken);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        var result = await query.OrderBy(x => x.activity.DueAtUtc == null).ThenBy(x => x.activity.DueAtUtc ?? x.activity.OccurredAtUtc)
            .ThenByDescending(x => x.activity.OccurredAtUtc).ThenBy(x => x.activity.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new CrmActivityDto(x.activity.Id, x.activity.CustomerId, x.customer.FirstName + " " + x.customer.LastName,
                x.activity.OpportunityId, x.activity.CreatedByUserId, x.activity.Kind, x.activity.Subject, x.activity.Details,
                x.activity.OccurredAtUtc, x.activity.DueAtUtc, x.activity.CompletedAtUtc, x.activity.AssignedToUserId)).ToListAsync(cancellationToken);
        return new(await AddAssigneeNamesAsync(db, result, tenantContext.GetRequiredTenantId(), cancellationToken), total, openTasks, page, pageSize);
    }

    public async Task<CrmActivityDto> CreateActivityAsync(CreateCrmActivityRequest request, Guid actorId, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Kind)) throw new DomainException("El tipo de actividad no es válido.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == request.CustomerId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El cliente seleccionado no existe o está inactivo.");
        if (request.OpportunityId is { } opportunityId && !await db.Opportunities.AnyAsync(x => x.Id == opportunityId && x.CustomerId == customer.Id, cancellationToken))
            throw new DomainException("La oportunidad no pertenece al cliente seleccionado.");
        var assigneeName = await ValidateAssigneeAsync(db, tenantId, request.AssignedToUserId, cancellationToken);
        var activity = new CrmActivity(tenantId, customer.Id, request.OpportunityId, actorId, request.Kind,
            request.Subject, request.Details, clock.UtcNow, request.DueAtUtc, request.AssignedToUserId);
        db.CrmActivities.Add(activity);
        await db.SaveChangesAsync(cancellationToken);
        await db.Entry(activity).ReloadAsync(cancellationToken);
        return Map(activity, customer.FullName, assigneeName);
    }

    public async Task<CrmActivityDto> UpdateTaskAsync(Guid id, UpdateCrmTaskRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var activity = await db.CrmActivities.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("La tarea no existe.");
        if (Map(activity, "").EditVersion != request.ExpectedVersion)
            throw new ConcurrencyConflictException("La tarea cambió mientras la editabas. Actualiza el seguimiento y vuelve a intentarlo.");
        var customer = await db.Customers.SingleAsync(x => x.Id == activity.CustomerId, cancellationToken);
        var assigneeName = await ValidateAssigneeAsync(db, tenantContext.GetRequiredTenantId(), request.AssignedToUserId, cancellationToken);
        activity.RescheduleTask(request.Subject, request.Details, request.DueAtUtc, request.AssignedToUserId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await db.Entry(activity).ReloadAsync(cancellationToken);
        return Map(activity, customer.FullName, assigneeName);
    }

    public async Task<CrmActivityDto> CompleteTaskAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var activity = await db.CrmActivities.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("La tarea no existe.");
        var customer = await db.Customers.SingleAsync(x => x.Id == activity.CustomerId, cancellationToken);
        activity.Complete(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return Map(activity, customer.FullName, await GetAssigneeNameAsync(db, activity.AssignedToUserId, cancellationToken));
    }

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken)
    {
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }

    private async Task<string?> ValidateAssigneeAsync(StoreDbContext db, Guid tenantId, Guid? assignedToUserId, CancellationToken ct)
    {
        if (assignedToUserId is null) return null;
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == assignedToUserId && x.TenantId == tenantId, ct)
            ?? throw new DomainException("El responsable debe ser un usuario de esta empresa.");
        if (user.LockoutEnd is { } until && until > clock.UtcNow) throw new DomainException("El responsable seleccionado está desactivado o bloqueado.");
        if (!await TenantMemberQueries.ActiveMembers(db, tenantId, clock.UtcNow).AnyAsync(member => member.Id == user.Id, ct))
            throw new DomainException("El responsable debe tener el correo confirmado y un rol de acceso activo de esta empresa.");
        return user.DisplayName;
    }

    private async Task<string?> GetAssigneeNameAsync(StoreDbContext db, Guid? id, CancellationToken ct) => id is null ? null :
        await db.Users.AsNoTracking().Where(x => x.Id == id && x.TenantId == tenantContext.GetRequiredTenantId()).Select(x => x.DisplayName).SingleOrDefaultAsync(ct);

    private static async Task<IReadOnlyList<TDto>> AddAssigneeNamesAsync<TDto>(StoreDbContext db, IReadOnlyList<TDto> items, Guid tenantId, CancellationToken ct)
    {
        var ids = items.Select(x => x switch { OpportunityDto o => o.AssignedToUserId, CrmActivityDto a => a.AssignedToUserId, _ => null })
            .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        var names = ids.Length == 0 ? new Dictionary<Guid, string>() : await db.Users.AsNoTracking().Where(x => ids.Contains(x.Id) && x.TenantId == tenantId)
            .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
        return items.Select(x => x switch
        {
            OpportunityDto o => (TDto)(object)(o with { AssignedToName = o.AssignedToUserId is { } id && names.TryGetValue(id, out var name) ? name : null }),
            CrmActivityDto a => (TDto)(object)(a with { AssignedToName = a.AssignedToUserId is { } id && names.TryGetValue(id, out var name) ? name : null }),
            _ => x
        }).ToArray();
    }

    private static OpportunityDto Map(Opportunity opportunity, string customerName, string? assignedToName = null) => new(opportunity.Id, opportunity.CustomerId,
        customerName, opportunity.Title, opportunity.ExpectedValue, opportunity.ExpectedCloseDate, opportunity.Description,
        opportunity.Stage, opportunity.CreatedAtUtc, opportunity.AssignedToUserId, assignedToName);

    private static CrmActivityDto Map(CrmActivity activity, string customerName, string? assignedToName = null) => new(activity.Id, activity.CustomerId,
        customerName, activity.OpportunityId, activity.CreatedByUserId, activity.Kind, activity.Subject, activity.Details,
        activity.OccurredAtUtc, activity.DueAtUtc, activity.CompletedAtUtc, activity.AssignedToUserId, assignedToName);
}
