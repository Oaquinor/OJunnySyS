using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Accounting;

/// <summary>A monthly expense budget for an account, optionally scoped to a cost center.</summary>
public sealed class BudgetAllocation : TenantEntity
{
    private BudgetAllocation() { }

    public BudgetAllocation(Guid tenantId, DateOnly periodStart, Guid accountId, string accountCode, string accountName,
        decimal plannedAmount, Guid? costCenterId = null, string? costCenterCode = null, string? costCenterName = null) : base(tenantId)
    {
        ValidatePeriod(periodStart);
        ValidateAccount(accountId, accountCode, accountName);
        ValidateCostCenter(costCenterId, costCenterCode, costCenterName);
        PeriodStart = periodStart;
        AccountId = accountId;
        AccountCode = accountCode.Trim();
        AccountName = accountName.Trim();
        CostCenterId = costCenterId;
        CostCenterCode = costCenterCode?.Trim();
        CostCenterName = costCenterName?.Trim();
        PlannedAmount = ValidateAmount(plannedAmount);
        ScopeKey = costCenterId?.ToString("N") ?? "COMPANY";
    }

    public DateOnly PeriodStart { get; private set; }
    public Guid AccountId { get; private set; }
    public string AccountCode { get; private set; } = "";
    public string AccountName { get; private set; } = "";
    public Guid? CostCenterId { get; private set; }
    public string? CostCenterCode { get; private set; }
    public string? CostCenterName { get; private set; }
    public string ScopeKey { get; private set; } = "COMPANY";
    public decimal PlannedAmount { get; private set; }
    public long Revision { get; private set; }

    public void Revise(decimal plannedAmount, long expectedRevision)
    {
        if (Revision != expectedRevision) throw new ConcurrencyConflictException("El presupuesto cambió en otra sesión. Recarga antes de guardar.");
        PlannedAmount = ValidateAmount(plannedAmount);
        Revision = checked(Revision + 1);
        MarkUpdated();
    }

    private static void ValidatePeriod(DateOnly value)
    {
        if (value == default || value.Day != 1) throw new DomainException("El período del presupuesto debe ser el primer día del mes.");
    }

    private static void ValidateAccount(Guid id, string? code, string? name)
    {
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(code) || code.Trim().Length > 20 || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 120)
            throw new DomainException("La cuenta de gasto del presupuesto no es válida.");
    }

    private static void ValidateCostCenter(Guid? id, string? code, string? name)
    {
        if ((id is null) != (code is null) || (id is null) != (name is null) || id == Guid.Empty || code?.Trim().Length is < 2 or > 24 || name?.Trim().Length is < 2 or > 120)
            throw new DomainException("El centro de costo del presupuesto no está completo.");
    }

    private static decimal ValidateAmount(decimal value)
    {
        if (value <= 0 || value > 999999999999.99m || value != decimal.Round(value, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("El presupuesto debe ser mayor que cero, tener hasta dos decimales y estar dentro del límite permitido.");
        return value;
    }
}
