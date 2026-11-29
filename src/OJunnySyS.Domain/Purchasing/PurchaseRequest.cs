using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Purchasing;

public enum PurchaseRequestStatus { Draft, PendingApproval, Approved, Rejected, ConvertedToOrder, Cancelled }

/// <summary>A tenant-scoped request that must be approved before it can become a purchase order.</summary>
public sealed class PurchaseRequest : TenantEntity
{
    private readonly List<PurchaseRequestLine> _lines = [];
    private PurchaseRequest() { }

    public PurchaseRequest(Guid tenantId, string number, Guid requestedByUserId, Guid warehouseId,
        DateOnly neededBy, string? justification, IEnumerable<PurchaseRequestLine> lines) : base(tenantId)
    {
        if (string.IsNullOrWhiteSpace(number) || number.Trim().Length > 40)
            throw new DomainException("El número de solicitud no es válido.");
        if (requestedByUserId == Guid.Empty) throw new DomainException("El solicitante es obligatorio.");
        if (warehouseId == Guid.Empty) throw new DomainException("El almacén solicitado es obligatorio.");
        var detail = lines?.ToArray() ?? throw new DomainException("Agrega productos a la solicitud.");
        if (detail.Length is < 1 or > 200) throw new DomainException("La solicitud debe incluir entre 1 y 200 líneas.");
        if (detail.Any(x => x.TenantId != tenantId)) throw new DomainException("Todos los productos deben pertenecer a la empresa activa.");
        if (detail.GroupBy(x => x.ProductId).Any(x => x.Count() > 1)) throw new DomainException("Combina las cantidades de cada producto en una sola línea.");
        var note = justification?.Trim();
        if (note?.Length > 1000) throw new DomainException("La justificación no puede superar 1,000 caracteres.");

        Number = number.Trim();
        RequestedByUserId = requestedByUserId;
        WarehouseId = warehouseId;
        NeededBy = neededBy;
        Justification = string.IsNullOrWhiteSpace(note) ? null : note;
        _lines.AddRange(detail);
        Status = PurchaseRequestStatus.Draft;
    }

    public string Number { get; private set; } = string.Empty;
    public Guid RequestedByUserId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public DateOnly NeededBy { get; private set; }
    public string? Justification { get; private set; }
    public PurchaseRequestStatus Status { get; private set; }
    public Guid? DecidedByUserId { get; private set; }
    public DateTimeOffset? DecidedAtUtc { get; private set; }
    public string? DecisionNote { get; private set; }
    public Guid? PurchaseOrderId { get; private set; }
    public long Revision { get; private set; }
    public IReadOnlyCollection<PurchaseRequestLine> Lines => _lines;

    public void Submit(long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (Status != PurchaseRequestStatus.Draft) throw new DomainException("Solo se puede enviar una solicitud en borrador.");
        Status = PurchaseRequestStatus.PendingApproval;
        AdvanceRevision();
    }

    public void Approve(Guid approverId, string? note, long expectedRevision, DateTimeOffset nowUtc)
    {
        EnsureRevision(expectedRevision);
        if (Status != PurchaseRequestStatus.PendingApproval) throw new DomainException("Solo se puede aprobar una solicitud pendiente.");
        RecordDecision(approverId, note, nowUtc);
        Status = PurchaseRequestStatus.Approved;
        AdvanceRevision();
    }

    public void Reject(Guid approverId, string reason, long expectedRevision, DateTimeOffset nowUtc)
    {
        EnsureRevision(expectedRevision);
        if (Status != PurchaseRequestStatus.PendingApproval) throw new DomainException("Solo se puede rechazar una solicitud pendiente.");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("Indica el motivo del rechazo.");
        RecordDecision(approverId, reason, nowUtc);
        Status = PurchaseRequestStatus.Rejected;
        AdvanceRevision();
    }

    public void Cancel(long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (Status is not (PurchaseRequestStatus.Draft or PurchaseRequestStatus.PendingApproval))
            throw new DomainException("Solo se puede cancelar una solicitud en borrador o pendiente de aprobación.");
        Status = PurchaseRequestStatus.Cancelled;
        AdvanceRevision();
    }

    public void MarkConverted(Guid purchaseOrderId, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (Status != PurchaseRequestStatus.Approved || purchaseOrderId == Guid.Empty || PurchaseOrderId is not null)
            throw new DomainException("La solicitud aprobada no está disponible para convertirse en orden.");
        PurchaseOrderId = purchaseOrderId;
        Status = PurchaseRequestStatus.ConvertedToOrder;
        AdvanceRevision();
    }

    private void RecordDecision(Guid actorId, string? note, DateTimeOffset nowUtc)
    {
        if (actorId == Guid.Empty) throw new DomainException("El usuario que decide es obligatorio.");
        var normalized = note?.Trim();
        if (normalized?.Length > 500) throw new DomainException("La nota de decisión no puede superar 500 caracteres.");
        DecidedByUserId = actorId;
        DecidedAtUtc = nowUtc.ToUniversalTime();
        DecisionNote = string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private void EnsureRevision(long expected)
    {
        if (Revision != expected) throw new ConcurrencyConflictException("La solicitud cambió en otra sesión. Recarga antes de continuar.");
    }

    private void AdvanceRevision() { Revision = checked(Revision + 1); MarkUpdated(); }
}

public sealed class PurchaseRequestLine : TenantEntity
{
    private PurchaseRequestLine() { }

    public PurchaseRequestLine(Guid tenantId, Guid productId, string sku, string productName, int quantity,
        decimal estimatedUnitCost = 0m) : base(tenantId)
    {
        if (productId == Guid.Empty || string.IsNullOrWhiteSpace(sku) || sku.Trim().Length > 40)
            throw new DomainException("El producto de la solicitud no es válido.");
        if (string.IsNullOrWhiteSpace(productName) || productName.Trim().Length > 160)
            throw new DomainException("El nombre del producto no es válido.");
        if (quantity is < 1 or > 100000) throw new DomainException("La cantidad solicitada debe estar entre 1 y 100,000.");
        if (estimatedUnitCost is < 0 or > 9999999999.99m || estimatedUnitCost != decimal.Round(estimatedUnitCost, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("El costo estimado debe ser válido y tener hasta dos decimales.");
        ProductId = productId;
        Sku = sku.Trim();
        ProductName = productName.Trim();
        Quantity = quantity;
        EstimatedUnitCost = estimatedUnitCost;
    }

    public Guid PurchaseRequestId { get; private set; }
    public Guid ProductId { get; private set; }
    public string Sku { get; private set; } = string.Empty;
    public string ProductName { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal EstimatedUnitCost { get; private set; }
}
