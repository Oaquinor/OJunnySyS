using OJunnySyS.Domain.Reporting;

namespace OJunnySyS.Application.Abstractions;

public interface IDashboardWidgetPreferenceRepository
{
    Task<IReadOnlyList<DashboardWidgetPreference>> GetAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(IReadOnlyCollection<DashboardWidgetPreferenceSetting> settings, CancellationToken cancellationToken = default);
    Task ResetAsync(CancellationToken cancellationToken = default);
}
