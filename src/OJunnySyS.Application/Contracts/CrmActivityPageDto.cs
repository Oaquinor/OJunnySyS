namespace OJunnySyS.Application.Contracts;

public sealed record CrmActivityPageDto(IReadOnlyList<CrmActivityDto> Items, int TotalCount,
    int OpenTasksCount, int Page, int PageSize);
