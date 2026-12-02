using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class ExpenseService(IExpenseRepository repository, IBusinessClock clock)
{
    public async Task<IReadOnlyList<ExpenseDto>> GetRecentAsync(int take = 100, CancellationToken ct = default) =>
        (await repository.GetRecentAsync(Math.Clamp(take, 1, 250), ct)).Select(x => x.ToDto()).ToArray();

    public async Task<ExpenseDto> CreateAsync(CreateExpenseRequest request, Guid actorId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        if (request.IssuedOn > today) throw new DomainException("La fecha del gasto no puede estar en el futuro.");
        return (await repository.CreateAsync(request with
        {
            Description = request.Description?.Trim() ?? string.Empty,
            SupplierDocumentNumber = string.IsNullOrWhiteSpace(request.SupplierDocumentNumber) ? null : request.SupplierDocumentNumber.Trim(),
            RegisterCode = string.IsNullOrWhiteSpace(request.RegisterCode) ? null : request.RegisterCode.Trim().ToUpperInvariant()
        }, actorId, request.IssuedOn, ct)).ToDto();
    }
}
