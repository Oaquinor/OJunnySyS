namespace OJunnySyS.Application.Contracts;

public sealed record TenantRoleDto(Guid Id, string Name, IReadOnlyList<string> Permissions, int MemberCount, bool IsSystem, bool IsActive, long Revision);
public sealed record CreateTenantRoleRequest(string Name, IReadOnlyList<string> Permissions);
public sealed record UpdateTenantRoleRequest(string Name, IReadOnlyList<string> Permissions, long ExpectedRevision);
public sealed record SetTenantRoleActiveRequest(bool IsActive, long ExpectedRevision);
