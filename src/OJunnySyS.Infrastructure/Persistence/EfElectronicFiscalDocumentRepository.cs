using Microsoft.EntityFrameworkCore;
using System.Xml;
using System.Xml.Linq;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfElectronicFiscalDocumentRepository(IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext, ITenantAccessGuard tenantAccess, IBusinessClock clock,
    IDgiiConsumerInvoiceXmlBuilder xmlBuilder, IDgiiElectronicCreditNoteXmlBuilder creditNoteBuilder) : IElectronicFiscalDocumentRepository
{
    public async Task<ElectronicFiscalDocument> PrepareFromSaleAsync(Guid saleId, string documentType, string incomeType, CancellationToken cancellationToken = default)
    {
        documentType = documentType?.Trim() ?? string.Empty;
        if (documentType is not ("31" or "32")) throw new DomainException("El tipo de factura electrónica debe ser E31 o E32.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var tenant = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE")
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
        if (sale.Returns.Count != 0) throw new DomainException("La venta ya tiene devoluciones registradas. Emite el comprobante original antes de registrar devoluciones para mantener la secuencia fiscal.");
        var buyer = sale.CustomerId is { } customerId
            ? await db.Customers.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == customerId, cancellationToken)
            : null;
        if (documentType == "31" && (string.IsNullOrWhiteSpace(buyer?.TaxIdentifier) || string.IsNullOrWhiteSpace(buyer.Company ?? buyer.FullName)))
            throw new DomainException("La factura E31 requiere un cliente con RNC y razón social o nombre legal completos.");
        var ecnfType = documentType;
        var sequence = await db.ElectronicFiscalSequences.FromSqlInterpolated(
                $"SELECT * FROM ElectronicFiscalSequences WHERE TenantId = {tenantId} AND DocumentType = {ecnfType} AND IsActive = 1 AND ValidThrough >= {DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime)} ORDER BY ValidThrough, FirstNumber LIMIT 1 FOR UPDATE")
            .IgnoreQueryFilters().FirstOrDefaultAsync(cancellationToken)
            ?? throw new DomainException($"No hay un rango e-NCF E{documentType} activo y vigente. Registra la autorización DGII antes de emitir.");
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
            paymentType, payments, lines, documentType, sequence.ValidThrough, sale.DueDate,
            tenant.BusinessMunicipality, tenant.BusinessProvince);
        var unsignedXml = xmlBuilder.Build(draft);
        var document = new ElectronicFiscalDocument(tenantId, saleId, documentType, eNcf, unsignedXml, issuedAt,
            documentType == "32" && sale.Total < 250_000m);
        db.ElectronicFiscalDocuments.Add(document);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return document;
    }

    public async Task<ElectronicFiscalDocument> PrepareFromReturnAsync(Guid returnId, string reason,
        CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var tenant = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La empresa activa no existe.");
        var saleReturn = await db.SaleReturns.FromSqlInterpolated(
                $"SELECT * FROM SaleReturns WHERE TenantId = {tenantId} AND Id = {returnId} FOR UPDATE")
            .IgnoreQueryFilters().SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La devolución no existe en esta empresa.");
        var existing = await db.ElectronicFiscalDocuments.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.SaleReturnId == returnId, cancellationToken);
        if (existing is not null) { await transaction.CommitAsync(cancellationToken); return existing; }
        var sale = await db.Sales.FromSqlInterpolated(
                $"SELECT * FROM Sales WHERE TenantId = {tenantId} AND Id = {saleReturn.SaleId} FOR UPDATE")
            .IgnoreQueryFilters().SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("No se encontró la venta original de esta devolución.");
        if (sale.FiscalNcf is not null || saleReturn.FiscalNcf is not null)
            throw new DomainException("Esta operación ya tiene comprobantes fiscales en papel. No se emitirá una nota e-CF duplicada.");
        await db.Entry(sale).Collection(nameof(Sale.Lines)).LoadAsync(cancellationToken);
        await db.Entry(saleReturn).Collection(nameof(SaleReturn.Lines)).LoadAsync(cancellationToken);
        var original = await db.ElectronicFiscalDocuments.IgnoreQueryFilters().SingleOrDefaultAsync(
            x => x.TenantId == tenantId && x.SaleId == sale.Id && x.SaleReturnId == null, cancellationToken)
            ?? throw new DomainException("La venta no tiene una factura e-CF original para referenciar.");
        if (original.DocumentType is not ("31" or "32") || original.Status is not
            (ElectronicFiscalDocumentStatus.Accepted or ElectronicFiscalDocumentStatus.AcceptedWithObservations))
            throw new DomainException("La nota de crédito requiere una factura e-CF 31/32 aceptada por DGII.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 90)
            throw new DomainException("Indica una razón de nota de crédito de hasta 90 caracteres.");

        var businessNow = clock.ToBusinessTime(clock.UtcNow);
        var sequence = await db.ElectronicFiscalSequences.FromSqlInterpolated(
                $"SELECT * FROM ElectronicFiscalSequences WHERE TenantId = {tenantId} AND DocumentType = {"34"} AND IsActive = 1 AND ValidThrough >= {DateOnly.FromDateTime(businessNow.DateTime)} ORDER BY ValidThrough, FirstNumber LIMIT 1 FOR UPDATE")
            .IgnoreQueryFilters().FirstOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("No hay un rango e-NCF E34 activo y vigente. Registra la autorización DGII antes de emitir.");
        var eNcf = sequence.Issue(DateOnly.FromDateTime(businessNow.DateTime));
        var lines = saleReturn.Lines.Select(returnedLine =>
        {
            var originalLine = sale.Lines.SingleOrDefault(x => x.Id == returnedLine.SaleLineId)
                ?? throw new DomainException("Una línea de la devolución ya no coincide con la factura original.");
            return new DgiiInvoiceLine(returnedLine.Sku, returnedLine.ProductName, returnedLine.Quantity,
                returnedLine.UnitPrice, returnedLine.DiscountAmount, returnedLine.LineTotal, returnedLine.TaxAmount,
                originalLine.DgiiTaxIndicator, returnedLine.TaxRate);
        }).ToArray();
        var sourceXml = ParseFiscalXml(original.UnsignedXml);
        var header = sourceXml.Element("Encabezado") ?? throw new DomainException("La factura e-CF original no tiene encabezado fiscal.");
        var issuer = header.Element("Emisor") ?? throw new DomainException("La factura e-CF original no contiene los datos del emisor.");
        var buyer = header.Element("Comprador");
        var idDoc = header.Element("IdDoc") ?? throw new DomainException("La factura e-CF original no contiene los datos del documento.");
        var phone = issuer.Descendants("TelefonoEmisor").FirstOrDefault()?.Value;
        var draft = new DgiiElectronicCreditNoteDraft(RequiredXmlValue(issuer, "RNCEmisor"), RequiredXmlValue(issuer, "RazonSocialEmisor"),
            RequiredXmlValue(issuer, "DireccionEmisor"), phone, OptionalXmlValue(issuer, "CorreoEmisor"),
            buyer is null ? null : OptionalXmlValue(buyer, "RNCComprador"),
            buyer is null ? null : OptionalXmlValue(buyer, "RazonSocialComprador"),
            buyer is null ? null : OptionalXmlValue(buyer, "CorreoComprador"),
            buyer is null ? null : OptionalXmlValue(buyer, "DireccionComprador"), eNcf, businessNow, businessNow,
            OptionalXmlValue(idDoc, "TipoIngresos") ?? "01", RequiredXmlValue(idDoc, "TipoPago"), original.ENcf,
            original.IssuedAtUtc, saleReturn.Total == sale.Total ? 1 : 3, reason.Trim(), lines,
            tenant.BusinessMunicipality, tenant.BusinessProvince);
        var unsignedXml = creditNoteBuilder.Build(draft);
        var document = new ElectronicFiscalDocument(tenantId, sale.Id, "34", eNcf, unsignedXml, businessNow,
            isConsumerSummary: false, saleReturnId: saleReturn.Id);
        db.ElectronicFiscalDocuments.Add(document);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return document;
    }

    public async Task<ElectronicFiscalDocument?> GetBySaleAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        var tenantId = await EnsureTenantAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        return await db.ElectronicFiscalDocuments.AsNoTracking().Where(x => x.SaleId == saleId && x.SaleReturnId == null)
            .OrderByDescending(x => x.IssuedAtUtc).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ElectronicFiscalDocument?> GetByReturnAsync(Guid returnId, CancellationToken cancellationToken = default)
    {
        var tenantId = await EnsureTenantAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        return await db.ElectronicFiscalDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.SaleReturnId == returnId, cancellationToken);
    }

    public async Task<IReadOnlyList<ElectronicFiscalDocument>> GetByReturnsAsync(IReadOnlyCollection<Guid> returnIds,
        CancellationToken cancellationToken = default)
    {
        if (returnIds.Count == 0) return [];
        if (returnIds.Count > 500) throw new DomainException("Consulta demasiadas devoluciones a la vez.");
        var ids = returnIds.Where(x => x != Guid.Empty).Distinct().ToArray();
        var tenantId = await EnsureTenantAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        return await db.ElectronicFiscalDocuments.AsNoTracking().Where(x => x.SaleReturnId != null && ids.Contains(x.SaleReturnId.Value))
            .ToListAsync(cancellationToken);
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

    public Task<ElectronicFiscalDocument> RecordRecoveredTrackAsync(Guid id, string trackId,
        ElectronicFiscalDocumentStatus status, string? responseCode, string? responseMessage, bool? sequenceUsed,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(id, x => x.RecordRecoveredTrack(trackId, status, responseCode, responseMessage, sequenceUsed), cancellationToken);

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

    private static XElement ParseFiscalXml(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml) || xml.Length > 2_000_000)
            throw new DomainException("La factura fiscal original está vacía o supera el tamaño permitido.");
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
            MaxCharactersInDocument = 2_000_000, MaxCharactersFromEntities = 0 };
        using var input = new StringReader(xml);
        using var reader = XmlReader.Create(input, settings);
        return XDocument.Load(reader).Root ?? throw new DomainException("La factura fiscal original no tiene raíz XML.");
    }

    private static string RequiredXmlValue(XElement element, string name) => OptionalXmlValue(element, name)
        ?? throw new DomainException($"Falta {name} en la factura e-CF original.");

    private static string? OptionalXmlValue(XElement element, string name)
    {
        var value = element.Elements().FirstOrDefault(x => x.Name.LocalName == name)?.Value.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private async Task<StoreDbContext> CreateDbContextAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }
}
