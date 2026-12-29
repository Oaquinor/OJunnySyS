using OJunnySyS.Application.Contracts;
namespace OJunnySyS.Application.Abstractions;
public interface ICooperativeRepository
{
    Task<CooperativeBoard> LoadAsync(string? search = null, int page = 1, CancellationToken ct = default);
    Task<CooperativeOptionPage> LookupAsync(string kind, string? search = null, int page = 1, Guid? selectedId = null, CancellationToken ct = default);
    Task<Guid> AddMemberAsync(CreateCooperativeMemberRequest request, CancellationToken ct = default);
    Task<Guid> AddAccountAsync(CreateCooperativeAccountRequest request, CancellationToken ct = default);
    Task<Guid> AddBankAccountAsync(CreateCooperativeBankAccountRequest request, CancellationToken ct = default);
    Task<Guid> DraftMovementAsync(CreateCooperativeMovementRequest request, CancellationToken ct = default);
    Task ConfirmMovementAsync(Guid id, ConfirmCooperativeMovementRequest request, CancellationToken ct = default);
    Task CancelMovementAsync(Guid id, long revision, CancellationToken ct = default);
    Task<Guid> DraftLoanAsync(CreateCooperativeLoanRequest request, CancellationToken ct = default);
    Task SubmitLoanAsync(Guid id, long revision, CancellationToken ct = default);
    Task ReviewLoanAsync(Guid id, ReviewCooperativeLoanRequest request, CancellationToken ct = default);
    Task CancelLoanAsync(Guid id, long revision, CancellationToken ct = default);
    Task<CooperativeStatement> StatementAsync(Guid accountId, CancellationToken ct = default);
}
