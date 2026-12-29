using OJunnySyS.Domain.Common;
namespace OJunnySyS.Domain.Accounting;

public sealed class FixedAssetApproval : TenantEntity
{
    private FixedAssetApproval() { }
    public FixedAssetApproval(FixedAssetAccountingBasis basis, Guid actor) : base(basis.TenantId)
    {
        if (actor == Guid.Empty) throw new DomainException("Identifica al usuario que autoriza.");
        AssetId = basis.AssetId; AssetRevision = basis.AssetRevision;
        AcquisitionJournalId = basis.AcquisitionJournalId;
        AcquisitionAccountId = basis.AcquisitionAccountId; AccumulatedAccountId = basis.AccumulatedAccountId;
        ExpenseAccountId = basis.ExpenseAccountId; StartDate = basis.StartDate;
        Cost = basis.Cost; Residual = basis.Residual; LifeMonths = basis.LifeMonths;
        ApprovedBy = actor; ApprovedAtUtc = DateTimeOffset.UtcNow;
        Method = "StraightLineFullMonth"; ConfirmedContraAsset = true;
    }
    public Guid AssetId { get; private set; }
    public long AssetRevision { get; private set; }
    public Guid AcquisitionJournalId { get; private set; }
    public Guid AcquisitionAccountId { get; private set; }
    public Guid AccumulatedAccountId { get; private set; }
    public Guid ExpenseAccountId { get; private set; }
    public DateOnly StartDate { get; private set; }
    public decimal Cost { get; private set; }
    public decimal Residual { get; private set; }
    public int LifeMonths { get; private set; }
    public Guid ApprovedBy { get; private set; }
    public DateTimeOffset ApprovedAtUtc { get; private set; }
    public string Method { get; private set; } = "";
    public bool ConfirmedContraAsset { get; private set; }
}
