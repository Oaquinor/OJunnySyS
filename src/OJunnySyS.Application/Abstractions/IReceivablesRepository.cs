using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IReceivablesRepository
{
    Task<ReceivablesAgingPageData> GetOpenReceivablesPageAsync(DateOnly asOfDate, int page, int pageSize, CancellationToken cancellationToken = default);
}
