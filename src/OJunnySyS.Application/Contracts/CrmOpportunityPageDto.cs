namespace OJunnySyS.Application.Contracts;

public sealed record CrmOpportunityPageDto(IReadOnlyList<OpportunityDto> Items, int TotalCount,
    int OpenCount, decimal OpenValue, int Page, int PageSize);
