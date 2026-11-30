using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfPurchaseRequestRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IPurchaseRequestRepository
{
    public async Task<PagedResult<PurchaseRequest>> GetPageAsync(string? search, PurchaseRequestStatus? status,
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var db = await OpenTenantContextAsync(cancellationToken);
        await using (db)
        {
            var query = Filter(db.PurchaseRequests.AsNoTracking().AsSplitQuery().Include(x => x.Lines), search, status);
            var total = await query.CountAsync(cancellationToken);
            var size = Math.Clamp(pageSize, 1, 100);
            var pages = Math.Max(1, (int)Math.Ceiling(total / (double)size));
            var currentPage = Math.Clamp(page, 1, pages);
            var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
                .Skip((currentPage - 1) * size).Take(size).ToListAsync(cancellationToken);
            return new PagedResult<PurchaseRequest>(items, currentPage, size, total);
        }
    }

    public async Task<PurchaseRequest> CreateAsync(CreatePurchaseRequest request, Guid actorId, DateOnly today,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (actorId == Guid.Empty || actorId != tenantContext.CurrentUserId) throw new DomainException("El solicitante no coincide con la sesión autenticada.");
        if (request.NeededBy < today) throw new DomainException("La fecha requerida debe ser hoy o una fecha futura.");
        var requested = request.Lines?.ToArray() ?? throw new DomainException("Agrega productos a la solicitud.");
        if (requested.Length is < 1 or > 200 || requested.Any(x => x.ProductId == Guid.Empty || x.Quantity is < 1 or > 100000)
            || requested.Select(x => x.ProductId).Distinct().Count() != requested.Length)
            throw new DomainException("Incluye entre 1 y 200 productos distintos con cantidades válidas.");

        var tenantId = tenantContext.GetRequiredTenantId();
        var db = await OpenTenantContextAsync(cancellationToken);
        await using (db)
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La empresa activa no existe.");
            if (!await db.Warehouses.AnyAsync(x => x.Id == request.WarehouseId && x.IsActive, cancellationToken))
                throw new DomainException("Selecciona un almacén activo de esta empresa.");

            var productIds = requested.Select(x => x.ProductId).ToArray();
            var products = await db.Products.AsNoTracking().Where(x => productIds.Contains(x.Id) && x.IsActive)
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            if (products.Count != productIds.Length) throw new DomainException("Uno o más productos no existen o están inactivos en esta empresa.");

            var number = await NextNumberAsync(db, tenantId, today, cancellationToken);
            var lines = requested.Select(item =>
            {
                var product = products[item.ProductId];
                var estimatedCost = item.EstimatedUnitCost == 0m
                    ? decimal.Round(product.UnitCost, 2, MidpointRounding.AwayFromZero)
                    : item.EstimatedUnitCost;
                return new PurchaseRequestLine(tenantId, product.Id, product.Sku, product.DisplayName, item.Quantity, estimatedCost);
            }).ToArray();
            var entity = new PurchaseRequest(tenantId, number, actorId, request.WarehouseId, request.NeededBy, request.Justification, lines);
            db.PurchaseRequests.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return entity;
        }
    }

    public Task<PurchaseRequest> SubmitAsync(Guid id, long expectedRevision, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, request => request.Submit(expectedRevision), cancellationToken);

    public Task<PurchaseRequest> ApproveAsync(Guid id, Guid approverId, PurchaseRequestDecisionRequest request,
        DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        EnsureCurrentActor(approverId);
        return ChangeAsync(id, entity => entity.Approve(approverId, request.Note, request.ExpectedRevision, nowUtc), cancellationToken);
    }

    public Task<PurchaseRequest> RejectAsync(Guid id, Guid approverId, PurchaseRequestDecisionRequest request,
        DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        EnsureCurrentActor(approverId);
        return ChangeAsync(id, entity => entity.Reject(approverId, request.Note ?? string.Empty, request.ExpectedRevision, nowUtc), cancellationToken);
    }

    public Task<PurchaseRequest> CancelAsync(Guid id, long expectedRevision, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, entity => entity.Cancel(expectedRevision), cancellationToken);

    public async Task<PurchaseRequest> ConvertToOrderAsync(Guid id, ConvertPurchaseRequestRequest request, DateOnly today,
        CancellationToken cancellationToken = default)
    {
        if (request.SupplierId == Guid.Empty) throw new DomainException("Selecciona un proveedor para la orden.");
        if (request.DueDate is { } dueDate && dueDate < today) throw new DomainException("La fecha de vencimiento debe ser hoy o una fecha futura.");
        var tenantId = tenantContext.GetRequiredTenantId();
        var db = await OpenTenantContextAsync(cancellationToken);
        await using (db)
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var purchaseRequest = await db.PurchaseRequests
                .FromSqlInterpolated($"SELECT * FROM PurchaseRequests WHERE Id = {id} AND TenantId = {tenantId} FOR UPDATE")
                .AsSplitQuery().Include(x => x.Lines).SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("La solicitud no existe en esta empresa.");
            if (purchaseRequest.Revision != request.ExpectedRevision)
                throw new ConcurrencyConflictException("La solicitud cambió en otra sesión. Recarga antes de continuar.");
            if (purchaseRequest.Status != PurchaseRequestStatus.Approved)
                throw new DomainException("Solo una solicitud aprobada puede convertirse en orden.");

            var supplier = await db.Suppliers.FromSqlInterpolated($"SELECT * FROM Suppliers WHERE Id = {request.SupplierId} AND TenantId = {tenantId} AND IsActive = 1 FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El proveedor no existe o está inactivo.");
            var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken)
                ?? throw new DomainException("La empresa activa no existe.");
            var products = await db.Products.Include(x => x.TaxProfile)
                .Where(x => purchaseRequest.Lines.Select(line => line.ProductId).Contains(x.Id) && x.IsActive)
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            if (products.Count != purchaseRequest.Lines.Count) throw new DomainException("Uno o más productos de la solicitud ya no están disponibles.");

            var lines = purchaseRequest.Lines.Select(line =>
            {
                var product = products[line.ProductId];
                if (product.TaxProfileId is not null && product.TaxProfile is not { IsActive: true })
                    throw new DomainException($"El impuesto configurado para {product.Name} está inactivo o no existe.");
                var taxRate = product.TaxProfile?.Rate ?? product.TaxRateOverride ?? tenant.DefaultTaxRate;
                return new PurchaseOrderLine(product.Id, product.Sku, product.DisplayName, line.Quantity, line.EstimatedUnitCost, taxRate);
            }).ToArray();
            var number = $"C-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}";
            var order = new PurchaseOrder(tenantId, number, supplier, lines, request.Reference, request.DueDate,
                purchaseRequest.WarehouseId, purchaseRequest.Id);
            purchaseRequest.MarkConverted(order.Id, request.ExpectedRevision);
            db.PurchaseOrders.Add(order);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return purchaseRequest;
        }
    }

    private async Task<PurchaseRequest> ChangeAsync(Guid id, Action<PurchaseRequest> transition, CancellationToken ct)
    {
        var db = await OpenTenantContextAsync(ct);
        await using (db)
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var request = await db.PurchaseRequests.AsSplitQuery().Include(x => x.Lines)
                .SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new DomainException("La solicitud no existe en esta empresa.");
            transition(request);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("La solicitud cambió en otra sesión. Recarga antes de continuar."); }
            await transaction.CommitAsync(ct);
            return request;
        }
    }

    private static IQueryable<PurchaseRequest> Filter(IQueryable<PurchaseRequest> query, string? search, PurchaseRequestStatus? status)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Number.Contains(term) || (x.Justification != null && x.Justification.Contains(term))
                || x.Lines.Any(line => line.Sku.Contains(term) || line.ProductName.Contains(term)));
        }
        if (status is not null) query = query.Where(x => x.Status == status.Value);
        return query;
    }

    private static async Task<string> NextNumberAsync(StoreDbContext db, Guid tenantId, DateOnly today, CancellationToken ct)
    {
        var prefix = $"SOL-{today:yyyyMMdd}-";
        var numbers = await db.PurchaseRequests.AsNoTracking().Where(x => x.Number.StartsWith(prefix)).Select(x => x.Number).ToListAsync(ct);
        var sequence = numbers.Select(x => int.TryParse(x.AsSpan(prefix.Length), out var value) ? value : 0).DefaultIfEmpty().Max() + 1;
        if (sequence > 9999) throw new DomainException("Se agotó la numeración diaria de solicitudes de compra.");
        return $"{prefix}{sequence:0000}";
    }

    private async Task<StoreDbContext> OpenTenantContextAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, ct);
        var db = await contextFactory.CreateDbContextAsync(ct);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }

    private void EnsureCurrentActor(Guid actorId)
    {
        if (actorId == Guid.Empty || actorId != tenantContext.CurrentUserId)
            throw new DomainException("El aprobador no coincide con la sesión autenticada.");
    }
}
