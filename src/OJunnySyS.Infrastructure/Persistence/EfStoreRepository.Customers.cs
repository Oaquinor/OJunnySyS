using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfStoreRepository
{
    public async Task<IReadOnlyList<Customer>> SearchCustomersAsync(string? query, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await FilterCustomers(db.Customers.AsNoTracking(), query).OrderBy(x => x.FirstName).ThenBy(x => x.LastName).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Customer>> GetCustomersPageAsync(string? query, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var size = Math.Clamp(pageSize, 1, 100);
        return await FilterCustomers(db.Customers.AsNoTracking(), query).OrderBy(x => x.FirstName).ThenBy(x => x.LastName).ThenBy(x => x.Id)
            .Skip((Math.Max(1, page) - 1) * size).Take(size).ToListAsync(cancellationToken);
    }

    public async Task<int> CountCustomersAsync(string? query, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await FilterCustomers(db.Customers.AsNoTracking(), query).CountAsync(cancellationToken);
    }

    private static IQueryable<Customer> FilterCustomers(IQueryable<Customer> customers, string? query)
    {
        customers = customers.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            customers = customers.Where(x => x.FirstName.Contains(term) || x.LastName.Contains(term)
                || (x.FirstName + " " + x.LastName).Contains(term) || x.Email.Contains(term)
                || x.Phone.Contains(term) || (x.Company != null && x.Company.Contains(term)));
        }
        return customers;
    }

    public async Task<Customer?> GetCustomerAsync(Guid customerId, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == customerId, cancellationToken);
    }

    public async Task<IReadOnlyList<Sale>> GetCustomerSalesAsync(Guid customerId, int count = 100, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.Sales.AsNoTracking().Where(x => x.CustomerId == customerId)
            .Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(count, 1, 200)).ToListAsync(cancellationToken);
    }

    public async Task<CustomerStatementData> GetCustomerStatementDataAsync(Guid customerId, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var sales = db.Sales.AsNoTracking().Where(x => x.CustomerId == customerId && x.Status == SaleStatus.Completed);
        var openingDebits = await sales.Where(x => x.CreatedAtUtc < startUtc).SumAsync(x => (decimal?)x.Total, cancellationToken) ?? 0m;
        var openingSalePayments = await (from payment in db.SalePayments.AsNoTracking()
                                         join sale in sales on new { payment.TenantId, SaleId = payment.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                         where payment.CreatedAtUtc < startUtc
                                         select (decimal?)payment.Amount).SumAsync(cancellationToken) ?? 0m;
        var openingReceipts = await (from receipt in db.CustomerReceipts.AsNoTracking()
                                     join sale in sales on new { receipt.TenantId, SaleId = receipt.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                     where receipt.CreatedAtUtc < startUtc
                                     select (decimal?)receipt.Amount).SumAsync(cancellationToken) ?? 0m;
        var openingReturns = await (from creditNote in db.SaleReturns.AsNoTracking()
                                    join sale in sales on new { creditNote.TenantId, SaleId = creditNote.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                    where creditNote.CreatedAtUtc < startUtc
                                    select (decimal?)creditNote.Total).SumAsync(cancellationToken) ?? 0m;
        var opening = decimal.Round(openingDebits - openingSalePayments - openingReceipts - openingReturns, 2, MidpointRounding.AwayFromZero);

        var invoiceRows = await sales.Where(x => x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc)
            .Select(x => new { x.Id, x.Number, x.CreatedAtUtc, x.DueDate, x.Total, x.PaymentMethod })
            .ToListAsync(cancellationToken);
        var salePaymentRows = await (from payment in db.SalePayments.AsNoTracking()
                                     join sale in sales on new { payment.TenantId, SaleId = payment.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                     where payment.CreatedAtUtc >= startUtc && payment.CreatedAtUtc < endUtc
                                     select new { SaleId = sale.Id, sale.Number, payment.CreatedAtUtc, payment.Amount, payment.MethodName })
            .ToListAsync(cancellationToken);
        var receiptRows = await (from receipt in db.CustomerReceipts.AsNoTracking()
                                 join sale in sales on new { receipt.TenantId, SaleId = receipt.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                 where receipt.CreatedAtUtc >= startUtc && receipt.CreatedAtUtc < endUtc
                                 select new { SaleId = sale.Id, sale.Number, receipt.CreatedAtUtc, receipt.Amount, receipt.MethodName, receipt.Reference })
            .ToListAsync(cancellationToken);
        var creditNoteRows = await (from creditNote in db.SaleReturns.AsNoTracking()
                                    join sale in sales on new { creditNote.TenantId, SaleId = creditNote.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                    where creditNote.CreatedAtUtc >= startUtc && creditNote.CreatedAtUtc < endUtc
                                    select new { SaleId = sale.Id, creditNote.Number, creditNote.CreatedAtUtc, creditNote.Total })
            .ToListAsync(cancellationToken);
        var movements = new List<CustomerStatementMovement>(invoiceRows.Count + salePaymentRows.Count + receiptRows.Count + creditNoteRows.Count);
        movements.AddRange(invoiceRows.Select(x => new CustomerStatementMovement(x.Id, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Sale, x.PaymentMethod == PaymentMethod.Credit ? "Venta a crédito" : "Venta", x.DueDate, x.Total, 0m)));
        movements.AddRange(salePaymentRows.Select(x => new CustomerStatementMovement(x.SaleId, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Payment, $"Cobro · {x.MethodName}", null, 0m, x.Amount)));
        movements.AddRange(receiptRows.Select(x => new CustomerStatementMovement(x.SaleId, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Payment, $"Abono · {x.MethodName}{(string.IsNullOrWhiteSpace(x.Reference) ? "" : $" · {x.Reference}")}", null, 0m, x.Amount)));
        movements.AddRange(creditNoteRows.Select(x => new CustomerStatementMovement(x.SaleId, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.CreditNote, "Nota de crédito por devolución", null, 0m, x.Total)));
        return new CustomerStatementData(opening, movements);
    }

    public async Task<IReadOnlyList<Sale>> GetRecentSalesAsync(int count, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.Sales.AsNoTracking().Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(count, 1, 100)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Sale>> GetSalesInPeriodAsync(DateTimeOffset from, DateTimeOffset to, Guid? warehouseId = null, Guid? sellerUserId = null, string? documentNumber = null, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var query = db.Sales.AsNoTracking().AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).ThenInclude(x => x.Lines)
            .Where(x => (x.CreatedAtUtc >= from && x.CreatedAtUtc < to) || x.Returns.Any(credit => credit.CreatedAtUtc >= from && credit.CreatedAtUtc < to));
        if (warehouseId is { } warehouse) query = query.Where(x => x.WarehouseId == warehouse);
        if (sellerUserId is { } seller) query = query.Where(x => x.SellerUserId == seller);
        if (!string.IsNullOrWhiteSpace(documentNumber))
        {
            var term = documentNumber.Trim();
            query = query.Where(x => x.Number.Contains(term) || x.Returns.Any(credit => credit.Number.Contains(term)));
        }
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<Customer> CreateCustomerAsync(string firstName, string lastName, string email, string phone, string? company, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var customer = new Customer(tenantId, firstName, lastName, email, phone, company);
        await using var db = await CreateDbContextAsync(cancellationToken);
        if (await db.Customers.AnyAsync(x => x.Email == customer.Email, cancellationToken))
            throw new DomainException("Ya existe un cliente con ese correo.");
        db.Customers.Add(customer);
        await db.SaveChangesAsync(cancellationToken);
        return customer;
    }

    public async Task<Customer> UpdateCustomerAsync(Guid customerId, UpdateCustomerRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El cliente no existe o está inactivo.");
        if (customer.Revision != request.ExpectedRevision)
            throw new ConcurrencyConflictException("El cliente fue modificado por otra persona. Recarga la lista y vuelve a intentarlo.");
        customer.UpdateContact(request.FirstName, request.LastName, request.Email, request.Phone, request.Company);
        if (await db.Customers.AnyAsync(x => x.Id != customerId && x.Email == customer.Email, cancellationToken))
            throw new DomainException("Ya existe un cliente con ese correo.");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El cliente fue modificado por otra persona. Recarga la lista y vuelve a intentarlo."); }
        return customer;
    }

    public async Task<Customer> DeactivateCustomerAsync(Guid customerId, long expectedRevision, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El cliente no existe o ya está inactivo.");
        if (customer.Revision != expectedRevision)
            throw new ConcurrencyConflictException("El cliente fue modificado por otra persona. Recarga la lista y vuelve a intentarlo.");
        customer.Deactivate();
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El cliente fue modificado por otra persona. Recarga la lista y vuelve a intentarlo."); }
        return customer;
    }
}
