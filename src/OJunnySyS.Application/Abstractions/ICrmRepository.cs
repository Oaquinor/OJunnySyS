using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Crm;

namespace OJunnySyS.Application.Abstractions;

public interface ICrmRepository
{
    Task<CrmOpportunityPageDto> GetOpportunitiesPageAsync(Guid? customerId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<CrmActivityPageDto> GetAgendaPageAsync(CrmAgendaFilter filter, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<CrmActivityPageDto> GetActivitiesPageAsync(Guid? customerId, bool openTasksOnly, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OpportunityDto>> GetOpportunitiesAsync(Guid? customerId = null, CancellationToken cancellationToken = default);
    Task<OpportunityDto> CreateOpportunityAsync(CreateOpportunityRequest request, CancellationToken cancellationToken = default);
    Task<OpportunityDto> UpdateOpportunityAsync(Guid id, UpdateOpportunityRequest request, CancellationToken cancellationToken = default);
    Task<OpportunityDto> MoveOpportunityAsync(Guid id, OpportunityStage stage, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CrmActivityDto>> GetActivitiesAsync(Guid? customerId = null, bool openTasksOnly = false, CancellationToken cancellationToken = default);
    Task<CrmActivityDto> CreateActivityAsync(CreateCrmActivityRequest request, Guid actorId, CancellationToken cancellationToken = default);
    Task<CrmActivityDto> UpdateTaskAsync(Guid id, UpdateCrmTaskRequest request, CancellationToken cancellationToken = default);
    Task<CrmActivityDto> CompleteTaskAsync(Guid id, CancellationToken cancellationToken = default);
}
