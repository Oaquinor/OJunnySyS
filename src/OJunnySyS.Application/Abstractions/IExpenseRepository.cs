using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Abstractions;

public interface IExpenseRepository
{
    Task<IReadOnlyList<Expense>> GetRecentAsync(int take, CancellationToken cancellationToken = default);
    Task<Expense> CreateAsync(CreateExpenseRequest request, Guid actorId, DateOnly issuedOn, CancellationToken cancellationToken = default);
}
