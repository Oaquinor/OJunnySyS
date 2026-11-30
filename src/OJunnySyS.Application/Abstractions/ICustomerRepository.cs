using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface ICustomerRepository
{
    Task<IReadOnlyList<Customer>> SearchCustomersAsync(string? query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Customer>> GetCustomersPageAsync(string? query, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<int> CountCustomersAsync(string? query, CancellationToken cancellationToken = default);
    Task<Customer?> GetCustomerAsync(Guid customerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Sale>> GetCustomerSalesAsync(Guid customerId, int count = 100, CancellationToken cancellationToken = default);
    Task<CustomerStatementData> GetCustomerStatementDataAsync(Guid customerId, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken cancellationToken = default);
    Task<Customer> CreateCustomerAsync(string firstName, string lastName, string email, string phone, string? company,
        string? taxIdentifier = null, string? billingAddress = null, string? city = null, string? province = null,
        string? postalCode = null, string? notes = null, CancellationToken cancellationToken = default);
    Task<Customer> UpdateCustomerAsync(Guid customerId, UpdateCustomerRequest request, CancellationToken cancellationToken = default);
    Task<Customer> DeactivateCustomerAsync(Guid customerId, long expectedRevision, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CustomerContact>> GetCustomerContactsAsync(Guid customerId, CancellationToken cancellationToken = default);
    Task<CustomerContact> SaveCustomerContactAsync(Guid customerId, Guid? contactId, SaveCustomerContactRequest request, CancellationToken cancellationToken = default);
    Task DeactivateCustomerContactAsync(Guid customerId, Guid contactId, long expectedRevision, CancellationToken cancellationToken = default);
}
