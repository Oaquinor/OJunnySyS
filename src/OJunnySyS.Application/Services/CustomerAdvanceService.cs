using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Services;

public sealed class CustomerAdvanceService(ICustomerAdvanceRepository repository, IBusinessClock clock)
{
    public Task<IReadOnlyList<CustomerAdvanceBalanceDto>> GetAvailableAsync(string? search, CancellationToken ct = default) => repository.GetAvailableAsync(search, ct);
    public Task<IReadOnlyList<CustomerAdvanceInvoiceOptionDto>> GetOpenSalesAsync(Guid customerId, CancellationToken ct = default) => repository.GetOpenSalesAsync(customerId, ct);
    public Task<IReadOnlyList<CustomerAdvanceApplicationHistoryDto>> GetRecentApplicationsAsync(int limit = 50, CancellationToken ct = default) => repository.GetRecentApplicationsAsync(Math.Clamp(limit, 1, 100), ct);
    public Task<CustomerAdvance> RegisterAsync(CreateCustomerAdvanceRequest request, Guid actorId, CancellationToken ct = default) =>
        repository.RegisterAsync(request, actorId, DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime), ct);
    public Task<CustomerAdvanceApplication> ApplyAsync(CreateCustomerAdvanceApplicationRequest request, Guid actorId, CancellationToken ct = default) =>
        repository.ApplyAsync(request, actorId, DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime), ct);
}
