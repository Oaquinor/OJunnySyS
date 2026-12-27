using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Accounting;

/// <summary>Validated, immutable candidate for accounting approval; not a persisted approval or journal posting.</summary>
public sealed record FixedAssetAccountingBasis
{
    private FixedAssetAccountingBasis(Guid tenantId, Guid assetId, long assetRevision, Guid acquisitionJournalId,
        Guid acquisitionAccountId, Guid accumulatedAccountId, Guid expenseAccountId, DateOnly startDate,
        decimal cost, decimal residual, int lifeMonths)
    {
        TenantId = tenantId;
        AssetId = assetId;
        AssetRevision = assetRevision;
        AcquisitionJournalId = acquisitionJournalId;
        AcquisitionAccountId = acquisitionAccountId;
        AccumulatedAccountId = accumulatedAccountId;
        ExpenseAccountId = expenseAccountId;
        StartDate = startDate;
        Cost = cost;
        Residual = residual;
        LifeMonths = lifeMonths;
    }

    public Guid TenantId { get; }
    public Guid AssetId { get; }
    public long AssetRevision { get; }
    public Guid AcquisitionJournalId { get; }
    public Guid AcquisitionAccountId { get; }
    public Guid AccumulatedAccountId { get; }
    public Guid ExpenseAccountId { get; }
    public DateOnly StartDate { get; }
    public decimal Cost { get; }
    public decimal Residual { get; }
    public int LifeMonths { get; }

    public static FixedAssetAccountingBasis ValidateCandidate(FixedAsset asset, long expectedRevision,
        JournalEntry acquisition, ChartAccount acquisitionAccount, ChartAccount accumulatedAccount,
        ChartAccount expenseAccount, DateOnly startDate, bool confirmedStraightLineFullMonth,
        bool confirmedAccumulatedIsContraAsset)
    {
        if (asset.Revision != expectedRevision)
            throw new ConcurrencyConflictException("El activo cambió. Recarga su ficha.");
        if (!asset.IsActive)
            throw new DomainException("El activo debe estar vigente.");
        if (!confirmedStraightLineFullMonth || !confirmedAccumulatedIsContraAsset)
            throw new DomainException("Confirma explícitamente el método lineal por mes completo y la naturaleza contra-activo de la cuenta.");
        if (startDate == default || startDate.Day != 1 || startDate < new DateOnly(asset.AcquiredOn.Year, asset.AcquiredOn.Month, 1))
            throw new DomainException("Selecciona el primer día del mes de inicio aprobado, no anterior a la adquisición.");
        if (acquisition.TenantId != asset.TenantId || acquisition.Status != JournalEntryStatus.Posted ||
            acquisition.EntryDate != asset.AcquiredOn)
            throw new DomainException("Selecciona el asiento registrado de adquisición del activo en la empresa y fecha correctas.");
        var accounts = new[] { acquisitionAccount, accumulatedAccount, expenseAccount };
        if (accounts.Any(x => x.TenantId != asset.TenantId || !x.IsActive) ||
            accounts.Select(x => x.Id).Distinct().Count() != 3 ||
            acquisitionAccount.Type != AccountType.Asset || accumulatedAccount.Type != AccountType.Asset ||
            expenseAccount.Type != AccountType.Expense)
            throw new DomainException("Selecciona tres cuentas activas distintas de la empresa, de activo, depreciación acumulada y gasto.");
        var acquisitionNetDebit = acquisition.Lines.Where(x => x.AccountId == acquisitionAccount.Id).Sum(x => x.Debit - x.Credit);
        if (acquisitionNetDebit != asset.AcquisitionCost)
            throw new DomainException("El débito neto de la cuenta en el asiento fuente debe coincidir exactamente con el costo registrado; no se admite distribución implícita.");
        // Validate the complete date/amount range before carrying this candidate forward.
        _ = FixedAssetDepreciationCalculator.Preview(startDate, asset.AcquisitionCost, asset.ResidualValue, asset.UsefulLifeMonths);
        return new(asset.TenantId, asset.Id, asset.Revision, acquisition.Id, acquisitionAccount.Id,
            accumulatedAccount.Id, expenseAccount.Id, startDate, asset.AcquisitionCost, asset.ResidualValue, asset.UsefulLifeMonths);
    }
}
