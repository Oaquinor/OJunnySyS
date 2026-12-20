namespace OJunnySyS.Application.Contracts;

public sealed record TenantUserDto(Guid Id, string DisplayName, string Email, IReadOnlyList<string> Roles, bool IsActive, bool MustChangePassword, bool EmailConfirmed, DateTimeOffset? LockoutEnd)
{
    public IndividualAccess? ReceivablesOverride { get; init; }
    public IndividualAccess? AuditOverride { get; init; }
}
public enum IndividualAccess { Inherit, Grant, Deny }
public sealed record TenantMemberDto(Guid Id, string DisplayName);
public sealed record CreateTenantUserRequest(string DisplayName, string Email, IReadOnlyList<Guid> RoleIds);
public sealed record TenantInvitationTokenDto(TenantUserDto User, string Token);
public sealed record TenantInvitationResult(TenantUserDto User, bool EmailSent, string? LocalInvitationUrl);
public sealed record SetTenantUserActiveRequest(bool IsActive);
public sealed record SetTenantUserRolesRequest(IReadOnlyList<Guid> RoleIds);
