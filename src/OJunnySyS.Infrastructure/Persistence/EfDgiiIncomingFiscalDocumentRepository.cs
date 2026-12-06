using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Fiscal;
using System.Xml;
using System.Xml.Linq;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfDgiiIncomingFiscalDocumentRepository(IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext, ITenantAccessGuard tenantAccess)
    : IDgiiIncomingFiscalDocumentRepository
{
    public async Task<DgiiIncomingTenant?> FindTenantAsync(string taxIdentifier,
        CancellationToken cancellationToken = default)
    {
        var normalized = DigitsOnly(taxIdentifier);
        if (normalized.Length is not (9 or 11)) return null;

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var tenants = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Where(tenant => tenant.TaxIdentifier.Replace("-", string.Empty).Replace(" ", string.Empty)
                .Replace(".", string.Empty) == normalized)
            .Take(2).ToArrayAsync(cancellationToken);
        if (tenants.Length > 1)
            throw new InvalidOperationException("Hay más de una empresa registrada con el mismo RNC; la recepción DGII se bloqueó por seguridad.");
        if (tenants.Length == 0) return null;

        var tenant = tenants[0];
        var profile = await db.ElectronicFiscalProfiles.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(item => item.TenantId == tenant.Id, cancellationToken);
        return new(tenant.Id, tenant, profile);
    }

    public async Task<Guid?> FindIssuedDocumentIdAsync(Guid tenantId, string documentType,
        string electronicNcf, string issuerRnc, string buyerRnc,
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var signedXml = await db.ElectronicFiscalDocuments.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.DocumentType == documentType &&
                item.ENcf == electronicNcf && item.SignedXml != null)
            .Select(item => new { item.Id, item.SignedXml })
            .SingleOrDefaultAsync(cancellationToken);
        if (signedXml is null) return null;

        try
        {
            using var input = new StringReader(signedXml.SignedXml!);
            using var reader = XmlReader.Create(input, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 2_000_000,
                MaxCharactersFromEntities = 0
            });
            var xml = XDocument.Load(reader, LoadOptions.None);
            var header = xml.Root?.Elements().SingleOrDefault(element => element.Name.LocalName == "Encabezado");
            var issuer = header?.Elements().SingleOrDefault(element => element.Name.LocalName == "Emisor")?
                .Elements().SingleOrDefault(element => element.Name.LocalName == "RNCEmisor")?.Value;
            var buyer = header?.Elements().SingleOrDefault(element => element.Name.LocalName == "Comprador")?
                .Elements().SingleOrDefault(element => element.Name.LocalName == "RNCComprador")?.Value;
            return DigitsOnly(issuer ?? string.Empty) == DigitsOnly(issuerRnc) &&
                   DigitsOnly(buyer ?? string.Empty) == DigitsOnly(buyerRnc) ? signedXml.Id : null;
        }
        catch (XmlException) { return null; }
    }

    public async Task<IReadOnlyList<ReceivedElectronicFiscalDocument>> GetRecentAsync(int limit,
        CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return await db.ReceivedElectronicFiscalDocuments.AsNoTracking()
            .OrderByDescending(document => document.ReceivedAtUtc).ThenByDescending(document => document.Id)
            .Take(Math.Clamp(limit, 1, 200)).ToArrayAsync(cancellationToken);
    }

    public async Task<ReceivedElectronicFiscalDocument?> GetAsync(Guid id,
        CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return await db.ReceivedElectronicFiscalDocuments.AsNoTracking()
            .SingleOrDefaultAsync(document => document.Id == id, cancellationToken);
    }

    public async Task<DgiiStoredIncomingFiscalDocument> SaveAsync(Guid tenantId,
        DgiiIncomingFiscalDocument document, Guid? relatedIssuedDocumentId, string xmlSha256, string signedXml,
        string? signedAcknowledgementXml, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = null;
        var existing = await db.ReceivedElectronicFiscalDocuments.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(item => item.TenantId == tenantId && item.XmlSha256 == xmlSha256, cancellationToken);
        if (existing is not null) return new(existing, true);

        var received = new ReceivedElectronicFiscalDocument(tenantId, document.DocumentType, document.IssuerRnc,
            document.BuyerRnc, document.ElectronicNcf, document.CommercialState, xmlSha256, signedXml,
            signedAcknowledgementXml, DateTimeOffset.UtcNow, relatedIssuedDocumentId);
        db.ReceivedElectronicFiscalDocuments.Add(received);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new(received, false);
        }
        catch (DbUpdateException)
        {
            await using var retry = await contextFactory.CreateDbContextAsync(cancellationToken);
            var committed = await retry.ReceivedElectronicFiscalDocuments.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(item => item.TenantId == tenantId && item.XmlSha256 == xmlSha256, cancellationToken);
            if (committed is not null) return new(committed, true);
            throw;
        }
    }

    private static string DigitsOnly(string value) => string.Concat(value.Where(char.IsAsciiDigit));
}
