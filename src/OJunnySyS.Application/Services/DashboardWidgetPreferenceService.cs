using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Reporting;

namespace OJunnySyS.Application.Services;

public sealed class DashboardWidgetPreferenceService(IDashboardWidgetPreferenceRepository repository)
{
    private static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [DashboardWidgetKeys.PeriodSummary] = "Ventas y cartera del período",
        [DashboardWidgetKeys.DailySales] = "Tendencia diaria de ventas",
        [DashboardWidgetKeys.TodayOperations] = "Indicadores de hoy e inventario",
        [DashboardWidgetKeys.RecentActivity] = "Ventas recientes y accesos rápidos"
    };

    public async Task<IReadOnlyList<DashboardWidgetPreferenceDto>> GetAsync(CancellationToken ct = default)
    {
        var persisted = await repository.GetAsync(ct);
        var saved = persisted.ToDictionary(x => x.WidgetKey, StringComparer.Ordinal);
        var hasCompleteLayout = saved.Count == DashboardWidgetKeys.All.Count
            && DashboardWidgetKeys.All.All(saved.ContainsKey)
            && saved.Values.Select(x => x.SortOrder).Order().SequenceEqual(Enumerable.Range(1, DashboardWidgetKeys.All.Count));
        if (!hasCompleteLayout) saved.Clear();
        return DashboardWidgetKeys.All.Select((key, index) => saved.TryGetValue(key, out var item)
            ? new DashboardWidgetPreferenceDto(key, Labels[key], item.SortOrder, item.IsVisible)
            : new DashboardWidgetPreferenceDto(key, Labels[key], index + 1, true))
            .OrderBy(x => x.SortOrder).ToArray();
    }

    public Task SaveAsync(IReadOnlyCollection<DashboardWidgetPreferenceDto> settings, CancellationToken ct = default)
    {
        if (settings.Count != DashboardWidgetKeys.All.Count
            || settings.Select(x => x.WidgetKey).Distinct(StringComparer.Ordinal).Count() != DashboardWidgetKeys.All.Count
            || settings.Any(x => !DashboardWidgetKeys.All.Contains(x.WidgetKey, StringComparer.Ordinal))
            || settings.Select(x => x.SortOrder).Order().Where((value, index) => value != index + 1).Any())
            throw new DomainException("El orden debe incluir una sola vez cada componente válido del tablero.");
        if (!settings.Any(x => x.IsVisible))
            throw new DomainException("Deja visible al menos un componente del tablero.");

        var values = settings.Select(x => new DashboardWidgetPreferenceSetting(x.WidgetKey, x.SortOrder, x.IsVisible)).ToArray();
        return repository.SaveAsync(values, ct);
    }

    public Task ResetAsync(CancellationToken ct = default) => repository.ResetAsync(ct);
}
