using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Application.Services;

public sealed class PlatformManagementService(IPlatformManagementRepository repository)
{
    public async Task<IReadOnlyList<TenantSummary>> GetTenantsAsync(CancellationToken ct = default) =>
        (await repository.GetTenantsAsync(ct)).Select(x => Map(x.Tenant, x.UserCount)).ToArray();

    public async Task<PlatformManagementPage> GetManagementPageAsync(CancellationToken ct = default)
    {
        var tenants = await repository.GetTenantsAsync(ct);
        var plans = await repository.GetPlansAsync(ct);
        return new PlatformManagementPage(
            tenants.Select(x => Map(x.Tenant, x.UserCount)).ToArray(),
            plans.Select(x => new TenantPlanSummary(x.Id, x.Code, x.Name, x.MonthlyPrice, x.CurrencyCode, x.IsAvailable, x.MaxUsers, x.MaxProducts)).ToArray());
    }

    public async Task<TenantPlanSummary> SavePlanAsync(SaveTenantPlanRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var plan = new TenantPlan(request.Code, request.Name, request.MonthlyPrice, request.CurrencyCode, request.MaxUsers, request.MaxProducts);
        plan.Update(request.Name, request.MonthlyPrice, request.CurrencyCode, request.IsAvailable, request.MaxUsers, request.MaxProducts);
        var saved = await repository.SavePlanAsync(request.Id, plan, ct);
        return new TenantPlanSummary(saved.Id, saved.Code, saved.Name, saved.MonthlyPrice, saved.CurrencyCode, saved.IsAvailable, saved.MaxUsers, saved.MaxProducts);
    }

    public async Task<TenantSummary> CreateTenantAsync(CreateTenantRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!string.Equals(request.OwnerEmail.Trim(), request.AdministratorEmail.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new OJunnySyS.Domain.Common.DomainException("El correo responsable y el correo administrador deben coincidir para el alta inicial.");
        var tenant = new Tenant(request.Name, request.Slug, request.OwnerEmail, request.TimeZoneId, request.CurrencyCode);
        var saved = await repository.CreateTenantAsync(tenant, request.AdministratorName, request.AdministratorEmail, request.InitialPassword, ct);
        return Map(saved, 1);
    }

    public async Task<TenantSummary> SetTenantStatusAsync(Guid tenantId, bool active, string? planCode = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) throw new OJunnySyS.Domain.Common.DomainException("Selecciona una empresa válida.");
        var tenant = await repository.UpdateTenantStatusAsync(tenantId, active ? TenantStatus.Active : TenantStatus.Suspended, planCode, ct);
        return Map(tenant, 0);
    }

    private static TenantSummary Map(Tenant tenant, int userCount) => new(tenant.Id, tenant.Name, tenant.Slug, tenant.OwnerEmail,
        tenant.TimeZoneId, tenant.CurrencyCode, tenant.PlanCode, tenant.Status, tenant.TrialEndsAtUtc, tenant.CreatedAtUtc, userCount);
}
