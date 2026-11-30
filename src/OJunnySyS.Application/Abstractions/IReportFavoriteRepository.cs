using OJunnySyS.Domain.Reporting;

namespace OJunnySyS.Application.Abstractions;

public interface IReportFavoriteRepository
{
    Task<IReadOnlyList<ReportFavorite>> GetAsync(CancellationToken cancellationToken = default);
    Task SetAsync(string reportKey, bool isFavorite, CancellationToken cancellationToken = default);
}
