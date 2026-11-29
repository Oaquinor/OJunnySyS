using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IPayablesRepository
{
    Task<PayablesAgingPageData> GetOpenPayablesPageAsync(DateOnly asOfDate, int page, int pageSize, CancellationToken cancellationToken = default);
}
