using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Reporting;

namespace OJunnySyS.Application.Services;

public sealed class ReportFavoriteService(IReportFavoriteRepository repository)
{
    public Task<IReadOnlyList<ReportFavorite>> GetAsync(CancellationToken ct = default) => repository.GetAsync(ct);

    public Task SetAsync(string reportKey, bool isFavorite, CancellationToken ct = default)
    {
        if (!ReportFavoriteKeys.All.Contains(reportKey))
            throw new OJunnySyS.Domain.Common.DomainException("El informe seleccionado no está disponible para guardar como favorito.");
        return repository.SetAsync(reportKey, isFavorite, ct);
    }
}
