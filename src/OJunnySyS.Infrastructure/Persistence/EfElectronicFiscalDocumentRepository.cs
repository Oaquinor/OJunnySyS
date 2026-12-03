using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfElectronicFiscalDocumentRepository(IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext, ITenantAccessGuard tenantAccess, IBusinessClock clock,
    IDgiiConsumerInvoiceXmlBuilder xmlBuilder) : IElectronicFiscalDocumentRepository
{
    public async Task<ElectronicFiscalDocument> PrepareFromSaleAsync(Guid saleId, string incomeType, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La empresa activa no existe.");
        var sale = await db.Sales.FromSqlInterpolated($"SELECT * FROM Sales WHERE TenantId = {tenantId} AND Id = {saleId} FOR UPDATE")
            .IgnoreQueryFilters().SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La venta no existe en esta empresa.");
        var existing = await db.ElectronicFiscalDocuments.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.SaleId == saleId, cancellationToken);
        if (existing is not null) { await transaction.CommitAsync(cancellationToken); return existing; }
        if (sale.Status != SaleStatus.Completed || sale.FiscalNcf is not null)
            throw new DomainException("Solo se puede emitir e-CF para una venta completada que no tenga NCF en papel.");

        await db.Entry(sale).Collection(nameof(Sale.Lines)).LoadAsync(cancellationToken);
        await db.Entry(sale).Collection(nameof(Sale.Payments)).LoadAsync(cancellationToken);
        await db.Entry(sale).Collection(nameof(Sale.Returns)).LoadAsync(cancellationToken);
        if (sale.Returns.Count != 0) throw new DomainException("Esta venta tiene devoluciones. La emisión de notas de crédito electrónicas se habilitará en su flujo fiscal correspondiente.");
        var tenant = await db.Tenants.IgnoreQueryFilters().SingleAsync(x => x.Id == tenantId, cancellationToken);
        var buyer = sale.CustomerId is { } customerId
            ? await db.Customers.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == customerId, cancellationToken)
            : null;
        var ecnfType = "32";
        var sequence = await db.ElectronicFiscalSequences.FromSqlInterpolated(
                $"SELECT * FROM ElectronicFiscalSequences WHERE TenantId = {tenantId} AND DocumentType = {ecnfType} AND IsActive = 1 AND ValidThrough >= {DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime)} ORDER BY ValidThrough, FirstNumber LIMIT 1 FOR UPDATE")
            .IgnoreQueryFilters().FirstOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("No hay un rango e-NCF E32 activo y vigente. Registra la autorización DGII antes de emitir.");
        var issuedAt = clock.UtcNow;
        var businessDate = DateOnly.FromDateTime(clock.ToBusinessTime(issuedAt).DateTime);
        var eNcf = sequence.Issue(businessDate);
        var paymentType = sale.PaymentMethod == PaymentMethod.Credit ? "2" : "1";
        var payments = sale.Payments.Select(x => new DgiiInvoicePayment(x.Type switch
        {
            PaymentMethodType.Cash => "1", PaymentMethodType.Card => "3", PaymentMethodType.Transfer => "2", _ => "8"
        }, x.Amount)).ToArray();
        var lines = sale.Lines.Select(x => new DgiiInvoiceLine(x.Sku, x.ProductName, x.Quantity, x.UnitPrice,
            x.DiscountAmount, x.LineTotal, x.TaxAmount, x.DgiiTaxIndicator, x.TaxRate)).ToArray();
        var draft = new DgiiConsumerInvoiceDraft(tenant.TaxIdentifier, tenant.LegalName, tenant.BusinessAddress,
            tenant.BusinessPhone, tenant.OwnerEmail, buyer?.TaxIdentifier, buyer?.Company ?? buyer?.FullName,
            buyer?.Email, buyer?.BillingAddress, eNcf, issuedAt, issuedAt, incomeType,
            paymentType, payments, lines);
        var unsignedXml = xmlBuilder.Build(draft);
        var document = new ElectronicFiscalDocument(tenantId, saleId, "32", eNcf, unsignedXml, issuedAt,
            sale.Total < 250_000m);
        db.ElectronicFiscalDocuments.Add(document);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return document;
    }

    public async Task<ElectronicFiscalDocument?> GetBySaleAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        var tenantId = await EnsureTenantAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        return await db.ElectronicFiscalDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.SaleId == saleId, cancellationToken);
    }

    public async Task<ElectronicFiscalDocument> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = await EnsureTenantAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        return await db.ElectronicFiscalDocuments.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("El documento e-CF no existe en esta empresa.");
    }

    public Task<ElectronicFiscalDocument> RecordSignatureAsync(Guid id, string signedEcfXml, string? signedSubmissionXml, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, document => document.RecordSignature(signedEcfXml, signedSubmissionXml), cancellationToken);

    public async Task<bool> TryBeginSubmissionAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = await EnsureTenantAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var document = await LockDocumentAsync(db, tenantId, id, cancellationToken);
        if (document.Status != ElectronicFiscalDocumentStatus.Signed) return false;
        document.BeginSubmission();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public Task<ElectronicFiscalDocument> RecordTrackSubmissionAsync(Guid id, string environment, string? trackId, string? responseCode, string? responseMessage, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, x => x.RecordSubmission(environment, trackId, responseCode, responseMessage, clock.UtcNow), cancellationToken);

    public Task<ElectronicFiscalDocument> RecordSummarySubmissionAsync(Guid id, string environment, string? returnedENcf, string? responseCode, string? responseStatus, string? responseMessage, bool? sequenceUsed, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, x => x.RecordConsumerSummaryResult(environment, returnedENcf, responseCode, responseStatus, responseMessage, sequenceUsed, clock.UtcNow), cancellationToken);

    public Task<ElectronicFiscalDocument> RecordUnknownSubmissionAsync(Guid id, string environment, string message, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, x => x.RecordTransmissionUnknown(environment, message), cancellationToken);

    public Task<ElectronicFiscalDocument> RecordStatusAsync(Guid id, ElectronicFiscalDocumentStatus status, string? responseCode, string? responseMessage, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, x => x.RecordDgiiStatus(status, responseCode, responseMessage), cancellationToken);

    private async Task<ElectronicFiscalDocument> UpdateAsync(Guid id, Action<ElectronicFiscalDocument> update, CancellationToken cancellationToken)
    {
        var tenantId = await EnsureTenantAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var document = await LockDocumentAsync(db, tenantId, id, cancellationToken);
        update(document);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return document;
    }

    private static async Task<ElectronicFiscalDocument> LockDocumentAsync(StoreDbContext db, Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        await db.ElectronicFiscalDocuments.FromSqlInterpolated($"SELECT * FROM ElectronicFiscalDocuments WHERE TenantId = {tenantId} AND Id = {id} FOR UPDATE")
            .IgnoreQueryFilters().SingleOrDefaultAsync(cancellationToken)
        ?? throw new DomainException("El documento e-CF no existe en esta empresa.");

    private async Task<Guid> EnsureTenantAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        return tenantId;
    }

    private async Task<StoreDbContext> CreateDbContextAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }
}
