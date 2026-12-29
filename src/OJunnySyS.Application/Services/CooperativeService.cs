using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
namespace OJunnySyS.Application.Services;
public sealed class CooperativeService(ICooperativeRepository repository)
{
    public Task<CooperativeBoard> LoadAsync(string? search = null, int page = 1, CancellationToken ct = default) => repository.LoadAsync(search, page, ct);
    public Task<CooperativeOptionPage> LookupAsync(string kind, string? search = null, int page = 1, Guid? selectedId = null, CancellationToken ct = default) => repository.LookupAsync(kind, search, page, selectedId, ct);
    public Task<Guid> AddMemberAsync(CreateCooperativeMemberRequest request, CancellationToken ct = default) => repository.AddMemberAsync(request, ct);
    public Task<Guid> AddAccountAsync(CreateCooperativeAccountRequest request, CancellationToken ct = default) => repository.AddAccountAsync(request, ct);
    public Task<Guid> AddBankAccountAsync(CreateCooperativeBankAccountRequest request, CancellationToken ct = default) => repository.AddBankAccountAsync(request, ct);
    public Task<Guid> DraftMovementAsync(CreateCooperativeMovementRequest request, CancellationToken ct = default) => repository.DraftMovementAsync(request, ct);
    public Task ConfirmMovementAsync(Guid id, ConfirmCooperativeMovementRequest request, CancellationToken ct = default) => repository.ConfirmMovementAsync(id, request, ct);
    public Task CancelMovementAsync(Guid id, long revision, CancellationToken ct = default) => repository.CancelMovementAsync(id, revision, ct);
    public Task<Guid> DraftLoanAsync(CreateCooperativeLoanRequest request, CancellationToken ct = default) => repository.DraftLoanAsync(request, ct);
    public Task SubmitLoanAsync(Guid id, long revision, CancellationToken ct = default) => repository.SubmitLoanAsync(id, revision, ct);
    public Task ReviewLoanAsync(Guid id, ReviewCooperativeLoanRequest request, CancellationToken ct = default) => repository.ReviewLoanAsync(id, request, ct);
    public Task CancelLoanAsync(Guid id, long revision, CancellationToken ct = default) => repository.CancelLoanAsync(id, revision, ct);
    public Task<CooperativeStatement> StatementAsync(Guid accountId, CancellationToken ct = default) => repository.StatementAsync(accountId, ct);
}
