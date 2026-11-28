using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface ITenantRoleRepository
{
    Task<IReadOnlyList<TenantRoleDto>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<TenantRoleDto> CreateAsync(CreateTenantRoleRequest request, CancellationToken cancellationToken = default);
    Task<TenantRoleDto> UpdateAsync(Guid id, UpdateTenantRoleRequest request, CancellationToken cancellationToken = default);
    Task<TenantRoleDto> SetActiveAsync(Guid id, SetTenantRoleActiveRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
