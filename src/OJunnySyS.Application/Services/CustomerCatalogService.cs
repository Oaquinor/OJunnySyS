using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Customers;

namespace OJunnySyS.Application.Services;

public sealed class CustomerCatalogService(ICustomerCatalogRepository repository)
{
    public async Task<PagedResult<CustomerDto>> GetPageAsync(string? query, int page, int pageSize = 25, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await repository.CountCustomersAsync(query, cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);
        var customers = await repository.GetCustomersPageAsync(query, page, pageSize, cancellationToken);
        return new PagedResult<CustomerDto>(customers.Select(Map).ToArray(), page, pageSize, total);
    }

    private static CustomerDto Map(Customer customer) => new(customer.Id, customer.FullName, customer.Email, customer.Phone,
        customer.Company, customer.LifetimeValue, customer.Revision, customer.FirstName, customer.LastName, customer.CreatedAtUtc);
}
