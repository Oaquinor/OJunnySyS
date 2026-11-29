using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Services;

public sealed class SupplierAdvanceService(ISupplierAdvanceRepository repository, IBusinessClock clock)
{
    public Task<IReadOnlyList<SupplierAdvanceBalanceDto>> GetAvailableAsync(string? search, CancellationToken ct = default) =>
        repository.GetAvailableAsync(search, ct);

    public Task<IReadOnlyList<SupplierCreditInvoiceOptionDto>> GetOpenInvoicesForSupplierAsync(Guid supplierId, CancellationToken ct = default) =>
        repository.GetOpenInvoicesForSupplierAsync(supplierId, ct);

    public Task<IReadOnlyList<SupplierAdvanceApplicationHistoryDto>> GetRecentApplicationsAsync(int limit = 50, CancellationToken ct = default) =>
        repository.GetRecentApplicationsAsync(Math.Clamp(limit, 1, 100), ct);

    public async Task<SupplierAdvance> RegisterAsync(CreateSupplierAdvanceRequest request, Guid actorId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        return await repository.RegisterAsync(request, actorId, today, ct);
    }

    public async Task<SupplierAdvanceApplication> ApplyAsync(CreateSupplierAdvanceApplicationRequest request, Guid actorId,
        CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        return await repository.ApplyAsync(request, actorId, today, ct);
    }
}
