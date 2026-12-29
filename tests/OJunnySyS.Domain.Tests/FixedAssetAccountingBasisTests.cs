using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class FixedAssetAccountingBasisTests
{
    [TestMethod]
    public void Candidate_RequiresSourceAndExplicitPolicyAndSnapshotsValues()
    {
        var tenant = Guid.NewGuid();
        var acquired = new DateOnly(2026, 2, 12);
        var asset = new FixedAsset(tenant, "EQ1", "Equipo", "IT", acquired, 1000m, 100m, 12, "Oficina");
        var acquisition = new ChartAccount(tenant, "1100", "Activo", AccountType.Asset);
        var accumulated = new ChartAccount(tenant, "1190", "Depreciación acumulada", AccountType.Asset);
        var expense = new ChartAccount(tenant, "6100", "Depreciación", AccountType.Expense);
        var payable = new ChartAccount(tenant, "2100", "Por pagar", AccountType.Liability);
        JournalEntry Entry(decimal amount) => new(tenant, "JE-1", acquired, "Adquisición", Guid.NewGuid(),
            [new(tenant, acquisition.Id, acquisition.Code, acquisition.Name, amount, 0m),
             new(tenant, payable.Id, payable.Code, payable.Name, 0m, amount)]);
        var start = new DateOnly(2026, 3, 1);
        var source = Entry(1000m);
        var candidate = FixedAssetAccountingBasis.ValidateCandidate(asset, 0, source, acquisition, accumulated, expense, start, true, true);
        Assert.AreEqual(source.Id, candidate.AcquisitionJournalId);
        Assert.AreEqual(1000m, candidate.Cost);
        Assert.AreEqual(100m, candidate.Residual);
        Assert.AreEqual(start, candidate.StartDate);
        var approver = Guid.NewGuid();
        var approval = new FixedAssetApproval(candidate, approver);
        Assert.AreEqual(approver, approval.ApprovedBy);
        Assert.AreEqual(candidate.AssetRevision, approval.AssetRevision);
        Assert.AreEqual(candidate.AcquisitionJournalId, approval.AcquisitionJournalId);
        Assert.AreEqual("StraightLineFullMonth", approval.Method);
        Assert.IsTrue(approval.ConfirmedContraAsset);
        Assert.ThrowsExactly<DomainException>(() => new FixedAssetApproval(candidate, Guid.Empty));

        Assert.ThrowsExactly<DomainException>(() => FixedAssetAccountingBasis.ValidateCandidate(asset, 0, Entry(999m), acquisition, accumulated, expense, start, true, true));
        Assert.ThrowsExactly<DomainException>(() => FixedAssetAccountingBasis.ValidateCandidate(asset, 0, source, acquisition, accumulated, expense, start, false, true));
        Assert.ThrowsExactly<DomainException>(() => FixedAssetAccountingBasis.ValidateCandidate(asset, 0, source, acquisition, acquisition, expense, start, true, true));
        var otherTenantAccount = new ChartAccount(Guid.NewGuid(), "1190", "Otra empresa", AccountType.Asset);
        Assert.ThrowsExactly<DomainException>(() => FixedAssetAccountingBasis.ValidateCandidate(asset, 0, source, acquisition, otherTenantAccount, expense, start, true, true));
        Assert.ThrowsExactly<ConcurrencyConflictException>(() => FixedAssetAccountingBasis.ValidateCandidate(asset, 1, source, acquisition, accumulated, expense, start, true, true));

        asset.Revise("EQ1", "Equipo", "IT", acquired, 1200m, 100m, 12, "Oficina", null, 0);
        Assert.AreEqual(1000m, candidate.Cost, "Una propuesta conserva los parámetros evaluados.");
    }
}
