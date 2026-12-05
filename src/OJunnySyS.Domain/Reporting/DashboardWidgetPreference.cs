using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Reporting;

public static class DashboardWidgetKeys
{
    public const string PeriodSummary = "period-summary";
    public const string DailySales = "daily-sales";
    public const string TodayOperations = "today-operations";
    public const string RecentActivity = "recent-activity";

    public static readonly IReadOnlyList<string> All =
    [PeriodSummary, DailySales, TodayOperations, RecentActivity];
}

public sealed record DashboardWidgetPreferenceSetting(string WidgetKey, int SortOrder, bool IsVisible);

/// <summary>A user's order and visibility preference for one business dashboard widget.</summary>
public sealed class DashboardWidgetPreference : TenantEntity
{
    private DashboardWidgetPreference() { }

    public DashboardWidgetPreference(Guid tenantId, Guid userId, string widgetKey, int sortOrder, bool isVisible) : base(tenantId)
    {
        if (userId == Guid.Empty) throw new DomainException("El usuario del tablero es obligatorio.");
        if (!DashboardWidgetKeys.All.Contains(widgetKey, StringComparer.Ordinal))
            throw new DomainException("El componente seleccionado no pertenece al tablero.");
        if (sortOrder is < 1 or > 20) throw new DomainException("El orden del componente no es válido.");
        UserId = userId;
        WidgetKey = widgetKey;
        SortOrder = sortOrder;
        IsVisible = isVisible;
    }

    public Guid UserId { get; private set; }
    public string WidgetKey { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }
    public bool IsVisible { get; private set; }
}
