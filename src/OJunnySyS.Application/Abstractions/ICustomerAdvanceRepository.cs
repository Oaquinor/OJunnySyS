using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Abstractions;

public interface ICustomerAdvanceRepository
{
    Task<IReadOnlyList<CustomerAdvanceBalanceDto>> GetAvailableAsync(string? search, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerAdvanceInvoiceOptionDto>> GetOpenSalesAsync(Guid customerId, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerAdvanceApplicationHistoryDto>> GetRecentApplicationsAsync(int limit, CancellationToken ct = default);
    Task<CustomerAdvance> RegisterAsync(CreateCustomerAdvanceRequest request, Guid actorId, DateOnly today, CancellationToken ct = default);
    Task<CustomerAdvanceApplication> ApplyAsync(CreateCustomerAdvanceApplicationRequest request, Guid actorId, DateOnly today, CancellationToken ct = default);
}
