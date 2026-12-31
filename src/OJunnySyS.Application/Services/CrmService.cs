using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Crm;

namespace OJunnySyS.Application.Services;

public sealed class CrmService(ICrmRepository repository)
{
    public Task<CrmOpportunityPageDto> GetOpportunitiesPageAsync(Guid? customerId = null, int page = 1, int pageSize = 25,
        CancellationToken ct = default) => repository.GetOpportunitiesPageAsync(customerId, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);
    public Task<CrmActivityPageDto> GetAgendaPageAsync(CrmAgendaFilter filter, int page = 1, CancellationToken ct = default) =>
        repository.GetAgendaPageAsync(filter, Math.Max(1, page), 25, ct);

    public Task<CrmActivityPageDto> GetActivitiesPageAsync(Guid? customerId = null, bool openTasksOnly = false,
        int page = 1, int pageSize = 25, CancellationToken ct = default) =>
        repository.GetActivitiesPageAsync(customerId, openTasksOnly, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);
    public Task<IReadOnlyList<OpportunityDto>> GetOpportunitiesAsync(Guid? customerId = null, CancellationToken ct = default) => repository.GetOpportunitiesAsync(customerId, ct);
    public Task<OpportunityDto> CreateOpportunityAsync(CreateOpportunityRequest request, CancellationToken ct = default) => repository.CreateOpportunityAsync(request, ct);
    public Task<OpportunityDto> UpdateOpportunityAsync(Guid id, UpdateOpportunityRequest request, CancellationToken ct = default) => repository.UpdateOpportunityAsync(id, request, ct);
    public Task<OpportunityDto> MoveOpportunityAsync(Guid id, OpportunityStage stage, CancellationToken ct = default) => repository.MoveOpportunityAsync(id, stage, ct);
    public Task<IReadOnlyList<CrmActivityDto>> GetActivitiesAsync(Guid? customerId = null, bool openTasksOnly = false, CancellationToken ct = default) => repository.GetActivitiesAsync(customerId, openTasksOnly, ct);
    public Task<CrmActivityDto> CreateActivityAsync(CreateCrmActivityRequest request, Guid actorId, CancellationToken ct = default) => repository.CreateActivityAsync(request, actorId, ct);
    public Task<CrmActivityDto> UpdateTaskAsync(Guid id, UpdateCrmTaskRequest request, CancellationToken ct = default) => repository.UpdateTaskAsync(id, request, ct);
    public Task<CrmActivityDto> CompleteTaskAsync(Guid id, CancellationToken ct = default) => repository.CompleteTaskAsync(id, ct);
}
