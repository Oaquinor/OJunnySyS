using OJunnySyS.Domain.Customers;

namespace OJunnySyS.Application.Abstractions;

public interface ICustomerCatalogRepository
{
    Task<IReadOnlyList<Customer>> GetCustomersPageAsync(string? query, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<int> CountCustomersAsync(string? query, CancellationToken cancellationToken = default);
}
