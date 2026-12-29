namespace OJunnySyS.Application.Contracts;

public sealed record FixedAssetDto(Guid Id, string Code, string Name, string Category, DateOnly AcquiredOn,
    decimal AcquisitionCost, decimal ResidualValue, int UsefulLifeMonths, string Location, string? SourceReference,
    bool IsActive, long Revision);

public sealed record CreateFixedAssetRequest(string Code, string Name, string Category, DateOnly AcquiredOn,
    decimal AcquisitionCost, decimal ResidualValue, int UsefulLifeMonths, string Location, string? SourceReference);

public sealed record UpdateFixedAssetRequest(string Code, string Name, string Category, DateOnly AcquiredOn,
    decimal AcquisitionCost, decimal ResidualValue, int UsefulLifeMonths, string Location, string? SourceReference,
    long ExpectedRevision);

public sealed record SetFixedAssetActiveRequest(bool IsActive, long ExpectedRevision);

public sealed record FixedAssetDepreciationPeriodDto(DateOnly PeriodStart, int Sequence,
    decimal DepreciationAmount, decimal ClosingBookValue);

public sealed record FixedAssetDepreciationPreviewDto(Guid AssetId, string AssetCode, string AssetName,
    decimal AcquisitionCost, decimal ResidualValue, int UsefulLifeMonths,
    IReadOnlyList<FixedAssetDepreciationPeriodDto> Periods,
    string Disclaimer);

public sealed record FixedAssetSummaryDto(int RegisteredCount, int ActiveCount, decimal ActiveAcquisitionCost);

public sealed record ApproveFixedAssetRequest(long ExpectedRevision, Guid AcquisitionJournalId, Guid AcquisitionAccountId,
    Guid AccumulatedAccountId, Guid ExpenseAccountId, DateOnly StartDate, bool ConfirmedStraightLineFullMonth,
    bool ConfirmedContraAsset);
public sealed record FixedAssetApprovalDto(Guid Id, Guid AssetId, long AssetRevision, Guid AcquisitionJournalId,
    Guid AcquisitionAccountId, Guid AccumulatedAccountId, Guid ExpenseAccountId, DateOnly StartDate,
    decimal Cost, decimal Residual, int LifeMonths, Guid ApprovedBy, DateTimeOffset ApprovedAtUtc, string Method);
