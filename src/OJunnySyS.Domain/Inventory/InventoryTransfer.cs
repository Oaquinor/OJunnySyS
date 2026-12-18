using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Inventory;

public sealed class InventoryTransfer : TenantEntity
{
    private InventoryTransfer() { }

    public InventoryTransfer(Guid tenantId, Guid idempotencyKey, string requestFingerprint, Guid actorUserId,
        Guid productId, Guid sourceWarehouseId, Guid destinationWarehouseId, decimal quantity,
        string reference, decimal sourceBalance, decimal destinationBalance) : base(tenantId)
    {
        InventoryQuantity.Validate(destinationBalance);
        InventoryQuantity.Validate(sourceBalance);
        InventoryQuantity.Validate(quantity);
        if (idempotencyKey == Guid.Empty || actorUserId == Guid.Empty || productId == Guid.Empty ||
            sourceWarehouseId == Guid.Empty || destinationWarehouseId == Guid.Empty || sourceWarehouseId == destinationWarehouseId ||
            quantity <= 0 || sourceBalance < 0 || destinationBalance < quantity || requestFingerprint?.Length != 64 ||
            string.IsNullOrWhiteSpace(reference) || reference.Length > 100)
            throw new DomainException("Los datos del traslado no son válidos.");
        IdempotencyKey = idempotencyKey; RequestFingerprint = requestFingerprint; ActorUserId = actorUserId;
        ProductId = productId; SourceWarehouseId = sourceWarehouseId; DestinationWarehouseId = destinationWarehouseId;
        Quantity = quantity; Reference = reference; SourceBalance = sourceBalance; DestinationBalance = destinationBalance;
    }

    public Guid IdempotencyKey { get; private set; }
    public string RequestFingerprint { get; private set; } = string.Empty;
    public Guid ActorUserId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid SourceWarehouseId { get; private set; }
    public Guid DestinationWarehouseId { get; private set; }
    public decimal Quantity { get; private set; }
    public string Reference { get; private set; } = string.Empty;
    public decimal SourceBalance { get; private set; }
    public decimal DestinationBalance { get; private set; }
}
