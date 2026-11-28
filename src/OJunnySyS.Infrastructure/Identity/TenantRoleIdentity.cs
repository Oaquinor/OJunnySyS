using System.Security.Claims;

namespace OJunnySyS.Infrastructure.Identity;

public static class TenantRoleIdentity
{
    public const string ActiveClaimType = "ojunnysy:role-active";
    public const string RevisionClaimType = "ojunnysy:role-revision";

    public static string CustomRolePrefix(Guid tenantId) => $"OJS_T_{tenantId:N}_";
    public static string CustomRoleName(Guid tenantId, Guid roleId) => $"{CustomRolePrefix(tenantId)}{roleId:N}";
    public static bool IsCustomRole(string? name, Guid tenantId) =>
        name is not null && name.StartsWith(CustomRolePrefix(tenantId), StringComparison.Ordinal);

    public static bool IsBuiltInRole(string? name) => name is AppRoles.Administrator or AppRoles.Manager or AppRoles.Salesperson or AppRoles.Cashier or AppRoles.PurchasingAgent;

    public static string BuiltInRoleLabel(string name) => name switch
    {
        AppRoles.Administrator => "Administrador",
        AppRoles.Manager => "Gerente",
        AppRoles.Salesperson => "Vendedor",
        AppRoles.Cashier => "Cajero",
        AppRoles.PurchasingAgent => "Compras",
        _ => name
    };

    public static bool IsActive(IEnumerable<Claim> claims) =>
        claims.FirstOrDefault(x => x.Type == ActiveClaimType)?.Value != "false";

    public static long Revision(IEnumerable<Claim> claims) =>
        long.TryParse(claims.FirstOrDefault(x => x.Type == RevisionClaimType)?.Value, out var revision) ? revision : 0;
}
