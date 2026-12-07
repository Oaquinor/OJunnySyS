using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Audit;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfAuditLogRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IAuditLogRepository
{
    public async Task RecordReportExportAsync(ReportExportRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        var fields = new[] { "from", "to", "warehouseFilter", "sellerFilter", "documentFilter", "customerFilter" };
        var values = new[]
        {
            new AuditFieldChangeDto("Desde", null, request.From.ToString("yyyy-MM-dd"), false),
            new AuditFieldChangeDto("Hasta", null, request.To.ToString("yyyy-MM-dd"), false),
            new AuditFieldChangeDto("Almacén", null, request.HasWarehouseFilter ? "Filtrado" : "Todos", false),
            new AuditFieldChangeDto("Vendedor", null, request.HasSellerFilter ? "Filtrado" : "Todos", false),
            new AuditFieldChangeDto("Documento", null, request.HasDocumentFilter ? "Filtrado" : "Todos", false),
            new AuditFieldChangeDto("Cliente", null, request.HasCustomerFilter ? "Filtrado" : "Todos", false)
        };
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, tenantContext.CurrentUserId, null,
            AuditAction.Created, "Reportes", request.Type.ToString(), "ReportExport", Guid.NewGuid(),
            DateTimeOffset.UtcNow, "CSV preparado", null, request.Type.ToString(), null,
            JsonSerializer.Serialize(fields), JsonSerializer.Serialize(values)));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordReportReadAsync(ReportReadRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        var fields = new[] { "from", "to", "warehouseFilter", "sellerFilter", "documentFilter" };
        var values = new[]
        {
            new AuditFieldChangeDto("Desde", null, request.From.ToString("yyyy-MM-dd"), false),
            new AuditFieldChangeDto("Hasta", null, request.To.ToString("yyyy-MM-dd"), false),
            new AuditFieldChangeDto("Almacén", null, request.HasWarehouseFilter ? "Filtrado" : "Todos", false),
            new AuditFieldChangeDto("Vendedor", null, request.HasSellerFilter ? "Filtrado" : "Todos", false),
            new AuditFieldChangeDto("Documento", null, request.HasDocumentFilter ? "Filtrado" : "Todos", false)
        };
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, tenantContext.CurrentUserId, null,
            AuditAction.SecurityEvent, "Reportes", request.Type.ToString(), "ReportRead", Guid.NewGuid(),
            DateTimeOffset.UtcNow, "ReadSucceeded", null, request.Type.ToString(), request.CorrelationId,
            JsonSerializer.Serialize(fields), JsonSerializer.Serialize(values)));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordPrivateAttachmentReadAsync(PrivateAttachmentReadRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        var (module, screen, entityType) = request.Kind switch
        {
            PrivateAttachmentKind.SupplierInvoice => ("Compras", "Facturas de proveedor", "SupplierInvoiceAttachment"),
            PrivateAttachmentKind.ExpenseApproval => ("Gastos", "Solicitudes de gasto", "ExpenseApprovalAttachment"),
            _ => throw new OJunnySyS.Domain.Common.DomainException("El tipo del comprobante privado no es válido.")
        };
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, tenantContext.CurrentUserId, null,
            AuditAction.SecurityEvent, module, screen, entityType, request.AttachmentId,
            DateTimeOffset.UtcNow, "ReadSucceeded", null, request.IsArchiveExport ? "PrivateAttachmentArchiveExport" : "PrivateAttachmentRead", request.CorrelationId,
            null, null));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordCustomerStatementReadAsync(CustomerStatementReadRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        var fields = new[] { "Desde", "Hasta" };
        var values = new[]
        {
            new AuditFieldChangeDto("Desde", null, request.From.ToString("yyyy-MM-dd"), false),
            new AuditFieldChangeDto("Hasta", null, request.To.ToString("yyyy-MM-dd"), false)
        };
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, tenantContext.CurrentUserId, null,
            AuditAction.SecurityEvent, "CRM", "Estado de cuenta", "CustomerStatement", request.CustomerId,
            DateTimeOffset.UtcNow, "ReadSucceeded", null, "CustomerStatementRead", request.CorrelationId,
            JsonSerializer.Serialize(fields), JsonSerializer.Serialize(values)));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordSaleReceiptReadAsync(SaleReceiptReadRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, tenantContext.CurrentUserId, null,
            AuditAction.SecurityEvent, "Ventas", "Recibo", "SaleReceipt", request.SaleId,
            DateTimeOffset.UtcNow, "ReadSucceeded", null, "SaleReceiptRead", request.CorrelationId, null, null));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordSensitiveReadAsync(SensitiveReadRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        var (module, screen, entityType, eventCode) = request.Kind switch
        {
            SensitiveReadKind.IncomingFiscalDocument => ("Compras", "Documento fiscal recibido", "ReceivedElectronicFiscalDocument", "IncomingFiscalDocumentRead"),
            SensitiveReadKind.IncomingFiscalAcknowledgement => ("Compras", "Acuse fiscal recibido", "ReceivedElectronicFiscalDocument", "IncomingFiscalAcknowledgementRead"),
            SensitiveReadKind.CustomerProfile => ("CRM", "Ficha de cliente", "CustomerProfile", "CustomerProfileRead"),
            SensitiveReadKind.SubscriptionBillingPage => ("Suscripciones", "Plan y facturas", "TenantSubscription", "SubscriptionBillingPageRead"),
            _ => throw new OJunnySyS.Domain.Common.DomainException("El tipo de lectura protegida no es válido.")
        };
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, tenantContext.CurrentUserId, null,
            AuditAction.SecurityEvent, module, screen, entityType, request.RecordId,
            DateTimeOffset.UtcNow, "ReadSucceeded", null, eventCode, request.CorrelationId, null, null));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<AuditLogPageDto> GetReportExportPageAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        var query = db.TenantAuditEvents.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.Module == "Reportes" && x.EntityType == "ReportExport");
        var total = await query.CountAsync(cancellationToken);
        var skip = (int)Math.Min(int.MaxValue, (long)(page - 1) * pageSize);
        var rows = await query.OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id).Skip(skip).Take(pageSize)
            .Select(x => new { x.Id, x.ActorUserId, x.Screen, x.EntityId, x.OccurredAtUtc, x.Result, x.EventCode, x.CorrelationId, x.ChangedFieldsJson, x.ChangedValuesJson })
            .ToListAsync(cancellationToken);
        var actorIds = rows.Where(x => x.ActorUserId.HasValue).Select(x => x.ActorUserId!.Value).Distinct().ToArray();
        var actorNames = actorIds.Length == 0 ? new Dictionary<Guid, string>()
            : await db.Users.AsNoTracking().Where(x => x.TenantId == tenantId && actorIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);
        return new AuditLogPageDto(rows.Select(x => new AuditLogEntryDto(x.Id, x.ActorUserId,
            x.ActorUserId is { } actorId ? actorNames.GetValueOrDefault(actorId, "Usuario no disponible") : "Sistema",
            AuditAction.Created, "Reportes", x.Screen, "ReportExport", x.EntityId, x.OccurredAtUtc,
            x.Result, x.EventCode, x.CorrelationId, DeserializeFields(x.ChangedFieldsJson), DeserializeValues(x.ChangedValuesJson))).ToArray(), page, pageSize, total);
    }

    public async Task<AuditLogPageDto> GetPageAsync(AuditLogFilter filter, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;

        var query = db.TenantAuditEvents.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(filter.EntityType)) query = query.Where(x => x.EntityType.Contains(filter.EntityType));
        if (filter.Action is { } action) query = query.Where(x => x.Action == action);
        if (filter.ActorUserId is { } actorId) query = query.Where(x => x.ActorUserId == actorId);
        if (filter.FromUtc is { } from) query = query.Where(x => x.OccurredAtUtc >= from);
        if (filter.ToUtc is { } to) query = query.Where(x => x.OccurredAtUtc <= to);

        var totalCount = await query.CountAsync(cancellationToken);
        var skip = (int)Math.Min(int.MaxValue, (long)(filter.Page - 1) * filter.PageSize);
        var rows = await query.OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id)
            .Skip(skip).Take(filter.PageSize)
            .Select(x => new { x.Id, x.ActorUserId, x.Action, x.Module, x.Screen, x.EntityType, x.EntityId,
                x.OccurredAtUtc, x.Result, x.EventCode, x.CorrelationId, x.ChangedFieldsJson, x.ChangedValuesJson })
            .ToListAsync(cancellationToken);

        var actorIds = rows.Where(x => x.ActorUserId.HasValue).Select(x => x.ActorUserId!.Value).Distinct().ToArray();
        var actorNames = actorIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.Users.AsNoTracking().Where(x => x.TenantId == tenantId && actorIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);
        var items = rows.Select(x => new AuditLogEntryDto(x.Id, x.ActorUserId,
            x.ActorUserId is { } id ? actorNames.GetValueOrDefault(id, "Usuario no disponible") : "Sistema",
            x.Action, x.Module, x.Screen, x.EntityType, x.EntityId, x.OccurredAtUtc, x.Result, x.EventCode,
            x.CorrelationId, DeserializeFields(x.ChangedFieldsJson), DeserializeValues(x.ChangedValuesJson))).ToArray();
        return new AuditLogPageDto(items, filter.Page, filter.PageSize, totalCount);
    }

    private static IReadOnlyList<string> DeserializeFields(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    private static IReadOnlyList<AuditFieldChangeDto> DeserializeValues(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<AuditFieldChangeDto[]>(json) ?? []; }
        catch (JsonException) { return []; }
    }
}
