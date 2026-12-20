using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfCustomerRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : ICustomerRepository
{
    public async Task<IReadOnlyList<Customer>> SearchCustomersAsync(string? query, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await CustomerQueries.Filter(db.Customers.AsNoTracking(), query).OrderBy(x => x.FirstName).ThenBy(x => x.LastName).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Customer>> GetCustomersPageAsync(string? query, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var size = Math.Clamp(pageSize, 1, 100);
        return await CustomerQueries.Filter(db.Customers.AsNoTracking(), query).OrderBy(x => x.FirstName).ThenBy(x => x.LastName).ThenBy(x => x.Id)
            .Skip((Math.Max(1, page) - 1) * size).Take(size).ToListAsync(cancellationToken);
    }

    public async Task<int> CountCustomersAsync(string? query, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await CustomerQueries.Filter(db.Customers.AsNoTracking(), query).CountAsync(cancellationToken);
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
            .Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns)
            .OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(count, 1, 200)).ToListAsync(cancellationToken);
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
        var openingRefunds = await (from creditNote in db.SaleReturns.AsNoTracking()
                                    join sale in sales on new { creditNote.TenantId, SaleId = creditNote.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                    where creditNote.CreatedAtUtc < startUtc
                                    select (decimal?)creditNote.RefundAmount).SumAsync(cancellationToken) ?? 0m;
        var openingAdvances = await db.CustomerAdvances.AsNoTracking().Where(x => x.CustomerId == customerId && x.CreatedAtUtc < startUtc)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        var opening = decimal.Round(openingDebits - openingSalePayments - openingReceipts - openingReturns + openingRefunds - openingAdvances, 2, MidpointRounding.AwayFromZero);

        var invoiceRows = await sales.Where(x => x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc)
            .Select(x => new { x.Id, x.Number, x.CreatedAtUtc, x.DueDate, x.Total, x.PaymentMethod }).ToListAsync(cancellationToken);
        var salePaymentRows = await (from payment in db.SalePayments.AsNoTracking()
                                     join sale in sales on new { payment.TenantId, SaleId = payment.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                     where payment.CreatedAtUtc >= startUtc && payment.CreatedAtUtc < endUtc
                                     select new { SaleId = sale.Id, sale.Number, payment.CreatedAtUtc, payment.Amount, payment.MethodName }).ToListAsync(cancellationToken);
        var receiptRows = await (from receipt in db.CustomerReceipts.AsNoTracking()
                                 join sale in sales on new { receipt.TenantId, SaleId = receipt.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                 where receipt.CreatedAtUtc >= startUtc && receipt.CreatedAtUtc < endUtc
                                 select new { SaleId = sale.Id, sale.Number, ReceiptId = receipt.Id, ReceiptNumber = receipt.Number, receipt.ReversesReceiptId, receipt.CreatedAtUtc, receipt.Amount, receipt.MethodName, receipt.Reference }).ToListAsync(cancellationToken);
        var creditNoteRows = await (from creditNote in db.SaleReturns.AsNoTracking()
                                    join sale in sales on new { creditNote.TenantId, SaleId = creditNote.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                    where creditNote.CreatedAtUtc >= startUtc && creditNote.CreatedAtUtc < endUtc
                                    select new { SaleId = sale.Id, creditNote.Number, creditNote.CreatedAtUtc, creditNote.Total, creditNote.RefundAmount }).ToListAsync(cancellationToken);
        var advanceRows = await db.CustomerAdvances.AsNoTracking().Where(x => x.CustomerId == customerId && x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc)
            .Select(x => new { x.Number, x.CreatedAtUtc, x.Amount, x.MethodName, x.Reference }).ToListAsync(cancellationToken);
        var movements = new List<CustomerStatementMovement>(invoiceRows.Count + salePaymentRows.Count + receiptRows.Count + creditNoteRows.Count + advanceRows.Count);
        movements.AddRange(invoiceRows.Select(x => new CustomerStatementMovement(x.Id, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Sale, x.PaymentMethod == PaymentMethod.Credit ? "Venta a crédito" : "Venta", x.DueDate, x.Total, 0m)));
        movements.AddRange(salePaymentRows.Select(x => new CustomerStatementMovement(x.SaleId, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Payment, $"Cobro · {x.MethodName}", null, 0m, x.Amount)));
        var receiptIds = receiptRows.Select(x => x.ReceiptId).ToArray();
        var journals = await db.JournalEntries.AsNoTracking()
            .Where(e => e.TenantId == db.CurrentTenantId && e.SourceType == "CUSTOMERRECEIPT"
                && e.SourceId.HasValue && receiptIds.Contains(e.SourceId.Value))
            .Select(e => new { e.Id, e.SourceId, e.EntryDate })
            .ToDictionaryAsync(e => e.SourceId!.Value, cancellationToken);
        movements.AddRange(receiptRows.Select(x => new CustomerStatementMovement(x.SaleId, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Payment, $"{(x.ReversesReceiptId.HasValue ? "Reversión" : "Abono")} {x.ReceiptNumber} · {x.MethodName}{(string.IsNullOrWhiteSpace(x.Reference) ? "" : $" · {x.Reference}")}", null, Math.Max(0m, -x.Amount), Math.Max(0m, x.Amount))
            {
                Receipt = new StatementReceipt(x.ReceiptNumber, x.MethodName,
                    journals.GetValueOrDefault(x.ReceiptId)?.Id, journals.GetValueOrDefault(x.ReceiptId)?.EntryDate)
            }));
        movements.AddRange(creditNoteRows.Select(x => new CustomerStatementMovement(x.SaleId, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.CreditNote, "Nota de crédito por devolución", null, 0m, x.Total)));
        movements.AddRange(creditNoteRows.Where(x => x.RefundAmount > 0).Select(x => new CustomerStatementMovement(x.SaleId, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Refund, "Reembolso pagado al cliente", null, x.RefundAmount, 0m)));
        movements.AddRange(advanceRows.Select(x => new CustomerStatementMovement(Guid.Empty, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Payment, $"Anticipo recibido · {x.MethodName}{(string.IsNullOrWhiteSpace(x.Reference) ? "" : $" · {x.Reference}")}", null, 0m, x.Amount)));
        return new CustomerStatementData(opening, movements);
    }

    public async Task<Customer> CreateCustomerAsync(string firstName, string lastName, string email, string phone, string? company,
        string? taxIdentifier = null, string? billingAddress = null, string? city = null, string? province = null,
        string? postalCode = null, string? notes = null, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var customer = new Customer(tenantId, firstName, lastName, email, phone, company, taxIdentifier, billingAddress, city, province, postalCode, notes);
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
        customer.UpdateContact(request.FirstName, request.LastName, request.Email, request.Phone, request.Company,
            request.TaxIdentifier, request.BillingAddress, request.City, request.Province, request.PostalCode, request.Notes);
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

    public async Task<IReadOnlyList<CustomerContact>> GetCustomerContactsAsync(Guid customerId, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        if (!await db.Customers.AnyAsync(x => x.Id == customerId, cancellationToken)) return [];
        return await db.CustomerContacts.AsNoTracking().Where(x => x.CustomerId == customerId)
            .OrderByDescending(x => x.IsActive).ThenByDescending(x => x.IsPrimary).ThenBy(x => x.Name).ToListAsync(cancellationToken);
    }

    public async Task<CustomerContact> SaveCustomerContactAsync(Guid customerId, Guid? contactId, SaveCustomerContactRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        if (!await db.Customers.AnyAsync(x => x.Id == customerId && x.IsActive, cancellationToken))
            throw new DomainException("El cliente no existe o está inactivo.");

        CustomerContact contact;
        if (contactId is { } existingId)
        {
            contact = await db.CustomerContacts.SingleOrDefaultAsync(x => x.Id == existingId && x.CustomerId == customerId && x.IsActive, cancellationToken)
                ?? throw new DomainException("El contacto no existe o está inactivo.");
            if (request.ExpectedRevision is null || contact.Revision != request.ExpectedRevision)
                throw new ConcurrencyConflictException("El contacto cambió. Recarga la ficha e inténtalo otra vez.");
            contact.Update(request.Name, request.Role, request.Email, request.Phone, request.IsPrimary);
        }
        else
        {
            contact = new CustomerContact(tenantContext.GetRequiredTenantId(), customerId, request.Name, request.Role, request.Email, request.Phone, request.IsPrimary);
            db.CustomerContacts.Add(contact);
        }

        if (request.IsPrimary)
        {
            var others = await db.CustomerContacts.Where(x => x.CustomerId == customerId && x.Id != contact.Id && x.IsActive && x.IsPrimary).ToListAsync(cancellationToken);
            foreach (var other in others) other.SetPrimary(false);
        }
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El contacto cambió. Recarga la ficha e inténtalo otra vez."); }
        return contact;
    }

    public async Task DeactivateCustomerContactAsync(Guid customerId, Guid contactId, long expectedRevision, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var contact = await db.CustomerContacts.SingleOrDefaultAsync(x => x.Id == contactId && x.CustomerId == customerId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El contacto no existe o ya está inactivo.");
        if (contact.Revision != expectedRevision) throw new ConcurrencyConflictException("El contacto cambió. Recarga la ficha e inténtalo otra vez.");
        contact.Deactivate();
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El contacto cambió. Recarga la ficha e inténtalo otra vez."); }
    }

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }
}

internal static class CustomerQueries
{
    public static IQueryable<Customer> Filter(IQueryable<Customer> customers, string? query)
    {
        customers = customers.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            customers = customers.Where(x => x.FirstName.Contains(term) || x.LastName.Contains(term)
                || (x.FirstName + " " + x.LastName).Contains(term) || x.Email.Contains(term)
                || x.Phone.Contains(term) || (x.Company != null && x.Company.Contains(term))
                || (x.TaxIdentifier != null && x.TaxIdentifier.Contains(term)));
        }
        return customers;
    }
}
