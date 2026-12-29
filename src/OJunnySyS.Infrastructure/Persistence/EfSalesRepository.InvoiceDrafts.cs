using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfSalesRepository
{
    public async Task<SalesInvoiceDraftDto> CancelDraftAsync(Guid id, long expectedRevision, Guid actorId, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        await RequireInvoiceAccessAsync(db, actorId, ct);
        var draft = await db.SalesInvoiceDrafts.SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("El borrador no existe.");
        draft.Cancel(expectedRevision);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El borrador cambió antes de cancelarse. Recarga su estado."); }
        return MapDraft(draft);
    }
    public async Task<SalesInvoiceDraftDto> SaveDraftAsync(Guid? id, SaveSalesInvoiceDraftRequest request, Guid actorId, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        await RequireInvoiceAccessAsync(db, actorId, ct);
        var manualPrices = OJunnySyS.Application.Services.SalesInvoiceManualPriceRules.Validate(request.Invoice);
        if (manualPrices.Count > 0)
        {
            await RequireManualPriceAccessAsync(db, actorId, ct);
            var currency = await db.Tenants.Where(x => x.Id == tenantContext.GetRequiredTenantId()).Select(x => x.CurrencyCode).SingleAsync(ct);
            EnsureManualPriceCurrency(manualPrices, currency);
        }
        if (!await db.Customers.AnyAsync(x => x.Id == request.Invoice.CustomerId && x.IsActive, ct))
            throw new DomainException("Selecciona un cliente activo de esta empresa.");
        var productIds = request.Invoice.Lines.Select(x => x.ProductId).Distinct().ToArray();
        if (await db.Products.CountAsync(x => productIds.Contains(x.Id) && x.IsActive, ct) != productIds.Length)
            throw new DomainException("Uno de los artículos no está disponible en esta empresa.");
        var json = JsonSerializer.Serialize(request.Invoice);
        SalesInvoiceDraft draft;
        if (id is { } draftId)
        {
            draft = await db.SalesInvoiceDrafts.SingleOrDefaultAsync(x => x.Id == draftId, ct)
                ?? throw new DomainException("El borrador no existe.");
            if (request.ExpectedRevision is not { } revision) throw new DomainException("Falta la versión del borrador.");
            draft.Update(request.Title, json, revision);
        }
        else
        {
            draft = new(tenantContext.GetRequiredTenantId(), actorId, request.Title, json);
            db.SalesInvoiceDrafts.Add(draft);
        }
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El borrador cambió en otra sesión. Recarga antes de guardar."); }
        return MapDraft(draft);
    }
    public async Task<SalesInvoiceDraftDto?> GetDraftAsync(Guid id, Guid actorId, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        await RequireInvoiceAccessAsync(db, actorId, ct);
        var draft = await db.SalesInvoiceDrafts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (draft is null) return null;
        var result = MapDraft(draft);
        var productIds = result.Invoice.Lines.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Products.AsNoTracking().Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == result.Invoice.CustomerId, ct);
        return result with { CustomerName = customer?.FullName ?? "Cliente no disponible", Items = result.Invoice.Lines.Select(x =>
            new SalesInvoiceDraftItem(x.ProductId, products.GetValueOrDefault(x.ProductId)?.Sku ?? "", products.GetValueOrDefault(x.ProductId)?.DisplayName ?? "Artículo no disponible", x.Quantity, x.DiscountPercent)).ToArray() };
    }
    public async Task<PagedResult<SalesInvoiceDraftDto>> GetDraftsAsync(int page, int pageSize, Guid actorId, CancellationToken ct = default, SalesInvoiceDraftStatus status = SalesInvoiceDraftStatus.Draft)
    {
        await using var db = await CreateDbContextAsync(ct);
        await RequireInvoiceAccessAsync(db, actorId, ct);
        var query = db.SalesInvoiceDrafts.AsNoTracking().Where(x => x.Status == status);
        var total = await query.CountAsync(ct); pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        return new(items.Select(MapDraft).ToArray(), page, pageSize, total);
    }
    private static SalesInvoiceDraftDto MapDraft(SalesInvoiceDraft draft) => new(draft.Id, draft.Title,
        JsonSerializer.Deserialize<PrepareSalesInvoiceRequest>(draft.DocumentJson) ?? throw new DomainException("No se pudo leer el borrador."),
        draft.Revision, draft.Status, draft.IssuedSaleId, draft.CreatedAtUtc);
}
