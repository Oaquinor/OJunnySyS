using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface ITenantUserRepository
{
    Task<IReadOnlyList<TenantUserDto>> GetUsersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TenantMemberDto>> GetActiveMembersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TenantMemberDto>> GetActiveSalespeopleAsync(CancellationToken cancellationToken = default);
    Task<TenantInvitationTokenDto> CreateInvitationAsync(CreateTenantUserRequest request, CancellationToken cancellationToken = default);
    Task<TenantInvitationTokenDto> GetInvitationTokenAsync(Guid userId, CancellationToken cancellationToken = default);
    Task SetReadAccessAsync(Guid userId, string permission, IndividualAccess expected, IndividualAccess access, CancellationToken ct = default);
    Task RevokeSessionsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<TenantUserDto> SetActiveAsync(Guid userId, Guid actorId, bool isActive, CancellationToken cancellationToken = default);
    Task<TenantUserDto> SetRolesAsync(Guid userId, IReadOnlyList<Guid> roleIds, CancellationToken cancellationToken = default);
}
