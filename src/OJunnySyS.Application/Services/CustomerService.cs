using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;

namespace OJunnySyS.Application.Services;

public sealed class CustomerService(ICustomerRepository repository, IBusinessClock clock)
{
    public async Task<IReadOnlyList<CustomerDto>> SearchAsync(string? query, CancellationToken cancellationToken = default) =>
        (await repository.SearchCustomersAsync(query, cancellationToken)).Select(Map).ToArray();

    public Task<PagedResult<PosCustomerLookupDto>> GetPosLookupPageAsync(string? query, int page, int pageSize = 25, CancellationToken cancellationToken = default) =>
        GetPageAsync(query, page, pageSize, MapPosLookup, cancellationToken);

    public async Task<PosCustomerLookupDto?> GetPosLookupAsync(Guid id, CancellationToken cancellationToken = default) =>
        await repository.GetCustomerAsync(id, cancellationToken) is { } customer ? MapPosLookup(customer) : null;

    public Task<PagedResult<CustomerDto>> GetPageAsync(string? query, int page, int pageSize = 25, CancellationToken cancellationToken = default) =>
        GetPageAsync(query, page, pageSize, Map, cancellationToken);

    private async Task<PagedResult<TItem>> GetPageAsync<TItem>(string? query, int page, int pageSize,
        Func<Customer, TItem> map, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await repository.CountCustomersAsync(query, cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);
        var customers = await repository.GetCustomersPageAsync(query, page, pageSize, cancellationToken);
        return new PagedResult<TItem>(customers.Select(map).ToArray(), page, pageSize, total);
    }

    public async Task<CustomerDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var customer = await repository.GetCustomerAsync(id, cancellationToken);
        return customer is null ? null : Map(customer);
    }

    public async Task<IReadOnlyList<SaleDto>> GetSalesAsync(Guid customerId, int count = 100, CancellationToken cancellationToken = default) =>
        (await repository.GetCustomerSalesAsync(customerId, count, cancellationToken)).Select(SaleDtoMapper.ToDto).ToArray();

    public async Task<CustomerStatementReport> GetStatementAsync(Guid customerId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty) throw new DomainException("Selecciona un cliente para generar el estado de cuenta.");
        if (from > to) throw new DomainException("La fecha inicial debe ser anterior o igual a la fecha final.");
        if (to.DayNumber - from.DayNumber > 365) throw new DomainException("El período máximo del estado de cuenta es de 366 días.");
        var customer = await repository.GetCustomerAsync(customerId, cancellationToken)
            ?? throw new DomainException("El cliente no existe en la empresa activa.");
        var (startUtc, endUtc) = clock.GetUtcRange(from, to);
        var data = await repository.GetCustomerStatementDataAsync(customerId, startUtc, endUtc, cancellationToken);
        return CustomerStatementBuilder.Build(customerId, customer.FullName, from, to, data);
    }

    public async Task<CustomerDto> CreateAsync(string firstName, string lastName, string email, string phone, string? company,
        string? taxIdentifier = null, string? billingAddress = null, string? city = null, string? province = null,
        string? postalCode = null, string? notes = null, CancellationToken cancellationToken = default) =>
        Map(await repository.CreateCustomerAsync(firstName, lastName, email, phone, company, taxIdentifier, billingAddress, city, province, postalCode, notes, cancellationToken));

    public async Task<CustomerDto> UpdateAsync(Guid id, UpdateCustomerRequest request, CancellationToken cancellationToken = default) =>
        Map(await repository.UpdateCustomerAsync(id, request, cancellationToken));

    public async Task<CustomerDto> DeactivateAsync(Guid id, long expectedRevision, CancellationToken cancellationToken = default) =>
        Map(await repository.DeactivateCustomerAsync(id, expectedRevision, cancellationToken));

    public async Task<IReadOnlyList<CustomerContactDto>> GetContactsAsync(Guid customerId, CancellationToken cancellationToken = default) =>
        (await repository.GetCustomerContactsAsync(customerId, cancellationToken)).Select(MapContact).ToArray();

    public async Task<CustomerContactDto> SaveContactAsync(Guid customerId, Guid? contactId, SaveCustomerContactRequest request, CancellationToken cancellationToken = default) =>
        MapContact(await repository.SaveCustomerContactAsync(customerId, contactId, request, cancellationToken));

    public Task DeactivateContactAsync(Guid customerId, Guid contactId, long expectedRevision, CancellationToken cancellationToken = default) =>
        repository.DeactivateCustomerContactAsync(customerId, contactId, expectedRevision, cancellationToken);

    private static CustomerDto Map(Customer customer) => new(customer.Id, customer.FullName, customer.Email, customer.Phone,
        customer.Company, customer.LifetimeValue, customer.Revision, customer.FirstName, customer.LastName, customer.CreatedAtUtc,
        customer.TaxIdentifier, customer.BillingAddress, customer.City, customer.Province, customer.PostalCode, customer.Notes);

    private static PosCustomerLookupDto MapPosLookup(Customer customer) => new(customer.Id, customer.FullName, customer.TaxIdentifier, customer.IsActive);

    private static CustomerContactDto MapContact(CustomerContact contact) =>
        new(contact.Id, contact.Name, contact.Role, contact.Email, contact.Phone, contact.IsPrimary, contact.IsActive, contact.Revision);
}
