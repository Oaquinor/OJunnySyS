using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Reporting;

public static class ReportFavoriteKeys
{
    public const string Sales = "sales";
    public const string FinancialStatements = "financial-statements";
    public const string CashFlow = "cash-flow";
    public const string CostCenters = "cost-centers";
    public const string ProductProfitability = "product-profitability";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        Sales, FinancialStatements, CashFlow, CostCenters, ProductProfitability
    };
}

/// <summary>A report shortcut owned by one user inside one tenant.</summary>
public sealed class ReportFavorite : TenantEntity
{
    private ReportFavorite() { }

    public ReportFavorite(Guid tenantId, Guid userId, string reportKey) : base(tenantId)
    {
        if (userId == Guid.Empty) throw new DomainException("El usuario del favorito es obligatorio.");
        if (string.IsNullOrWhiteSpace(reportKey) || !ReportFavoriteKeys.All.Contains(reportKey.Trim()))
            throw new DomainException("El informe seleccionado no está disponible para guardar como favorito.");
        UserId = userId;
        ReportKey = reportKey.Trim();
    }

    public Guid UserId { get; private set; }
    public string ReportKey { get; private set; } = string.Empty;
}
