using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class PosCustomerLookupServiceTests
{
    [TestMethod]
    public async Task Pos_lookup_clamps_paging_and_projects_only_operational_customer_fields()
    {
        var active = new Customer(Guid.NewGuid(), "Ana", "Pérez", "ana@example.test", "8095550101", taxIdentifier: "001-1234567-8");
        var inactive = new Customer(Guid.NewGuid(), "Luis", "Gómez", "luis@example.test", "8095550102", taxIdentifier: "001-7654321-0");
        inactive.Deactivate();
        var repository = new CustomerRepositoryStub
        {
            TotalCount = 201,
            PageCustomers = [active],
            CustomersById = new Dictionary<Guid, Customer> { [active.Id] = active, [inactive.Id] = inactive }
        };
        var service = new CustomerService(repository, new BusinessClockStub());

        var page = await service.GetPosLookupPageAsync("Ana", page: 3, pageSize: 500);
        var inactiveLookup = await service.GetPosLookupAsync(inactive.Id);

        Assert.AreEqual("Ana", repository.LastQuery);
        Assert.AreEqual(3, repository.LastPage);
        Assert.AreEqual(100, repository.LastPageSize);
        Assert.AreEqual(3, page.Page);
        Assert.AreEqual(100, page.PageSize);
        Assert.AreEqual(201, page.TotalCount);
        Assert.AreEqual(1, page.Items.Count);
        Assert.AreEqual(active.Id, page.Items[0].Id);
        Assert.AreEqual("Ana Pérez", page.Items[0].Name);
        Assert.AreEqual("001-1234567-8", page.Items[0].TaxIdentifier);
        Assert.IsTrue(page.Items[0].IsActive);
        Assert.IsNotNull(inactiveLookup);
        Assert.IsFalse(inactiveLookup.IsActive);
    }

    private sealed class CustomerRepositoryStub : ICustomerRepository
    {
        public int TotalCount { get; init; }
        public IReadOnlyList<Customer> PageCustomers { get; init; } = [];
        public IReadOnlyDictionary<Guid, Customer> CustomersById { get; init; } = new Dictionary<Guid, Customer>();
        public string? LastQuery { get; private set; }
        public int LastPage { get; private set; }
        public int LastPageSize { get; private set; }

        public Task<int> CountCustomersAsync(string? query, CancellationToken cancellationToken = default)
        {
            LastQuery = query;
            return Task.FromResult(TotalCount);
        }

        public Task<IReadOnlyList<Customer>> GetCustomersPageAsync(string? query, int page, int pageSize, CancellationToken cancellationToken = default)
        {
            LastQuery = query;
            LastPage = page;
            LastPageSize = pageSize;
            return Task.FromResult(PageCustomers);
        }

        public Task<Customer?> GetCustomerAsync(Guid customerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(CustomersById.GetValueOrDefault(customerId));

        public Task<IReadOnlyList<Customer>> SearchCustomersAsync(string? query, CancellationToken cancellationToken = default) => throw Unsupported();
        public Task<IReadOnlyList<Sale>> GetCustomerSalesAsync(Guid customerId, int count = 100, CancellationToken cancellationToken = default) => throw Unsupported();
        public Task<CustomerStatementData> GetCustomerStatementDataAsync(Guid customerId, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken cancellationToken = default) => throw Unsupported();
        public Task<Customer> CreateCustomerAsync(string firstName, string lastName, string email, string phone, string? company, string? taxIdentifier = null, string? billingAddress = null, string? city = null, string? province = null, string? postalCode = null, string? notes = null, CancellationToken cancellationToken = default) => throw Unsupported();
        public Task<Customer> UpdateCustomerAsync(Guid customerId, UpdateCustomerRequest request, CancellationToken cancellationToken = default) => throw Unsupported();
        public Task<Customer> DeactivateCustomerAsync(Guid customerId, long expectedRevision, CancellationToken cancellationToken = default) => throw Unsupported();
        public Task<IReadOnlyList<CustomerContact>> GetCustomerContactsAsync(Guid customerId, CancellationToken cancellationToken = default) => throw Unsupported();
        public Task<CustomerContact> SaveCustomerContactAsync(Guid customerId, Guid? contactId, SaveCustomerContactRequest request, CancellationToken cancellationToken = default) => throw Unsupported();
        public Task DeactivateCustomerContactAsync(Guid customerId, Guid contactId, long expectedRevision, CancellationToken cancellationToken = default) => throw Unsupported();

        private static NotSupportedException Unsupported() => new("This test does not use this repository operation.");
    }

    private sealed class BusinessClockStub : IBusinessClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UnixEpoch;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instantUtc) => instantUtc;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => (DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly startInclusive, DateOnly endInclusive) => (DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
    }
}
