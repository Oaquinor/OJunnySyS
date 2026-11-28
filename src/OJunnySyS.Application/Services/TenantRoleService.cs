using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Services;

public sealed class TenantRoleService(ITenantRoleRepository repository)
{
    public IReadOnlyList<TenantPermission> GetPermissionCatalog() => TenantPermissions.All;

    public Task<IReadOnlyList<TenantRoleDto>> GetRolesAsync(CancellationToken ct = default) => repository.GetRolesAsync(ct);

    public Task<TenantRoleDto> CreateAsync(CreateTenantRoleRequest request, CancellationToken ct = default)
    {
        var name = NormalizeName(request.Name);
        var permissions = NormalizePermissions(request.Permissions);
        return repository.CreateAsync(new(name, permissions), ct);
    }

    public Task<TenantRoleDto> UpdateAsync(Guid id, UpdateTenantRoleRequest request, CancellationToken ct = default)
    {
        var name = NormalizeName(request.Name);
        var permissions = NormalizePermissions(request.Permissions);
        return repository.UpdateAsync(id, request with { Name = name, Permissions = permissions }, ct);
    }

    public Task<TenantRoleDto> SetActiveAsync(Guid id, SetTenantRoleActiveRequest request, CancellationToken ct = default) =>
        repository.SetActiveAsync(id, request, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => repository.DeleteAsync(id, ct);

    private static string NormalizeName(string? name)
    {
        var value = name?.Trim() ?? string.Empty;
        if (value.Length is < 2 or > 80 || value.Any(char.IsControl))
            throw new ArgumentException("El nombre del rol debe tener entre 2 y 80 caracteres.");
        return value;
    }

    private static IReadOnlyList<string> NormalizePermissions(IReadOnlyList<string>? permissions)
    {
        var values = (permissions ?? []).Distinct(StringComparer.Ordinal).ToArray();
        if (values.Any(code => !TenantPermissions.IsValid(code)))
            throw new ArgumentException("El rol contiene un permiso que no existe en el catálogo.");
        return values;
    }
}
