using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class TenantRoleServiceTests
{
    [TestMethod]
    public async Task Create_NormalizesNameAndDeduplicatesKnownPermissions()
    {
        var repository = new FakeRoleRepository();
        var service = new TenantRoleService(repository);

        await service.CreateAsync(new CreateTenantRoleRequest("  Supervisión  ", [TenantPermissions.ReportsRead, TenantPermissions.ReportsRead]));

        Assert.AreEqual("Supervisión", repository.Created!.Name);
        CollectionAssert.AreEqual(new[] { TenantPermissions.ReportsRead }, repository.Created.Permissions.ToArray());
    }

    [TestMethod]
    public async Task Create_RejectsUnknownPermissionBeforePersistence()
    {
        var repository = new FakeRoleRepository();
        var service = new TenantRoleService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(new CreateTenantRoleRequest("Inválido", ["all.access"])));

        Assert.IsNull(repository.Created);
    }

    [TestMethod]
    public async Task Update_RejectsNamesThatAreTooShort()
    {
        var repository = new FakeRoleRepository();
        var service = new TenantRoleService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.UpdateAsync(Guid.NewGuid(), new UpdateTenantRoleRequest("x", [], 1)));

        Assert.IsNull(repository.Updated);
    }

    private sealed class FakeRoleRepository : ITenantRoleRepository
    {
        public CreateTenantRoleRequest? Created { get; private set; }
        public UpdateTenantRoleRequest? Updated { get; private set; }

        public Task<IReadOnlyList<TenantRoleDto>> GetRolesAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TenantRoleDto>>([]);
        public Task<TenantRoleDto> CreateAsync(CreateTenantRoleRequest request, CancellationToken cancellationToken = default)
        {
            Created = request;
            return Task.FromResult(new TenantRoleDto(Guid.NewGuid(), request.Name, request.Permissions, 0, false, true, 1));
        }
        public Task<TenantRoleDto> UpdateAsync(Guid id, UpdateTenantRoleRequest request, CancellationToken cancellationToken = default)
        {
            Updated = request;
            return Task.FromResult(new TenantRoleDto(id, request.Name, request.Permissions, 0, false, true, request.ExpectedRevision + 1));
        }
        public Task<TenantRoleDto> SetActiveAsync(Guid id, SetTenantRoleActiveRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TenantRoleDto(id, "Rol", [], 0, false, request.IsActive, request.ExpectedRevision + 1));
        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
