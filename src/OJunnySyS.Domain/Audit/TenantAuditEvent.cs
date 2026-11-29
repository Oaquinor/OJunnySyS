using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Audit;

public enum AuditAction { Created, Updated, Deleted }

/// <summary>
/// Append-only record of a business entity change. It deliberately stores no field values or snapshots.
/// </summary>
public sealed class TenantAuditEvent : TenantEntity
{
    private TenantAuditEvent() { }

    public TenantAuditEvent(Guid tenantId, Guid? actorUserId, AuditAction action, string entityType, Guid entityId,
        DateTimeOffset occurredAtUtc, string? correlationId, string? changedFieldsJson) : base(tenantId)
    {
        if (actorUserId == Guid.Empty) throw new DomainException("El usuario de auditoría no es válido.");
        if (entityId == Guid.Empty) throw new DomainException("La entidad de auditoría no es válida.");
        if (string.IsNullOrWhiteSpace(entityType) || entityType.Length > 120) throw new DomainException("El tipo de entidad de auditoría no es válido.");
        if (!Enum.IsDefined(action)) throw new DomainException("La acción de auditoría no es válida.");
        if (string.IsNullOrWhiteSpace(correlationId)) correlationId = null;
        if (correlationId?.Length > 64) correlationId = correlationId[..64];
        if (changedFieldsJson?.Length > 4000) throw new DomainException("El resumen de campos de auditoría supera el límite permitido.");

        ActorUserId = actorUserId;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
        CorrelationId = correlationId;
        ChangedFieldsJson = changedFieldsJson;
    }

    public Guid? ActorUserId { get; private set; }
    public AuditAction Action { get; private set; }
    public string EntityType { get; private set; } = string.Empty;
    public Guid EntityId { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public string? CorrelationId { get; private set; }
    public string? ChangedFieldsJson { get; private set; }
}
