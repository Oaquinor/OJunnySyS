using OJunnySyS.Domain.Cooperatives;
namespace OJunnySyS.Application.Contracts;
public sealed record CooperativeOption(Guid Id, string Name);
public sealed record CooperativeOptionPage(IReadOnlyList<CooperativeOption> Items, int Page, int TotalCount, CooperativeOption? Selected = null, int PageSize = 25);
public sealed record CooperativeMemberDto(Guid Id, Guid CustomerId, string Code, string Name, string? Employer, Guid? CostCenterId);
public sealed record CooperativeAccountDto(Guid Id, Guid MemberId, string Code, string Currency, decimal Balance, long Revision, string MemberName = "");
public sealed record CooperativeBankAccountDto(Guid Id, Guid MemberId, string Bank, string MaskedNumber, string MemberName = "");
public sealed record CooperativeMovementDto(Guid Id, Guid AccountId, CooperativeMovementKind Kind, decimal Amount, DateOnly OccurredOn,
    string Reference, CooperativeDocumentStatus Status, Guid CreatedBy, Guid? ConfirmedBy, DateTimeOffset? ConfirmedAtUtc, long Revision, string AccountCode = "", string Currency = "");
public sealed record CooperativeLoanDto(Guid Id, Guid MemberId, decimal Principal, string Currency, string Purpose, CooperativeLoanStatus Status, long Revision, string MemberName = "", Guid CreatedBy = default,
    Guid? ReviewedBy = null, DateTimeOffset? ReviewedAtUtc = null, string? ReviewReason = null, string? ReviewEvidence = null, string? ReviewerName = null);
public sealed record CooperativeBoard(IReadOnlyList<CooperativeMemberDto> Members, IReadOnlyList<CooperativeAccountDto> Accounts,
    IReadOnlyList<CooperativeMovementDto> Movements, IReadOnlyList<CooperativeLoanDto> Loans,
    IReadOnlyList<CooperativeBankAccountDto> BankAccounts, bool CanManage, bool CanConfirm, int Page, bool MembersHasMore, bool AccountsHasMore, bool MovementsHasMore, bool LoansHasMore, bool CanReviewLoan = false, Guid CurrentActorId = default);
public sealed record CreateCooperativeMemberRequest(Guid CustomerId, string Code, string? Employer, Guid? CostCenterId);
public sealed record CreateCooperativeAccountRequest(Guid MemberId, string Code, string Currency);
public sealed record CreateCooperativeBankAccountRequest(Guid MemberId, string Bank, string AccountNumber);
public sealed record CreateCooperativeMovementRequest(Guid AccountId, Guid RequestId, CooperativeMovementKind Kind, decimal Amount, DateOnly OccurredOn, string Reference);
public sealed record ConfirmCooperativeMovementRequest(long ExpectedRevision, long ExpectedAccountRevision);
public sealed record CooperativeRevisionRequest(long ExpectedRevision);
public sealed record ReviewCooperativeLoanRequest(bool? Favorable, string Reason, string Evidence, long ExpectedRevision);
public sealed record CreateCooperativeLoanRequest(Guid MemberId, Guid RequestId, decimal Principal, string Currency, string Purpose);
public sealed record CooperativeStatement(CooperativeAccountDto Account, IReadOnlyList<CooperativeMovementDto> Entries);
