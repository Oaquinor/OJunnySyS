using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Audit;

public enum AuditAction { Created, Updated, Deleted, SecurityEvent }

/// <summary>
/// Append-only record of a business entity change. Optional before/after data must contain only safe values.
/// </summary>
public sealed class TenantAuditEvent : TenantEntity
{
    private TenantAuditEvent() { }

    public TenantAuditEvent(Guid tenantId, Guid? actorUserId, Guid? subjectUserId, AuditAction action,
        string module, string? screen, string entityType, Guid entityId, DateTimeOffset occurredAtUtc,
        string result, string? reason, string? eventCode, string? correlationId, string? changedFieldsJson,
        string? changedValuesJson) : base(tenantId)
    {
        if (actorUserId == Guid.Empty) throw new DomainException("El usuario de auditoría no es válido.");
        if (subjectUserId == Guid.Empty) throw new DomainException("El sujeto de auditoría no es válido.");
        if (entityId == Guid.Empty) throw new DomainException("La entidad de auditoría no es válida.");
        if (string.IsNullOrWhiteSpace(module) || module.Length > 80) throw new DomainException("El módulo de auditoría no es válido.");
        if (string.IsNullOrWhiteSpace(entityType) || entityType.Length > 120) throw new DomainException("El tipo de entidad de auditoría no es válido.");
        if (!Enum.IsDefined(action)) throw new DomainException("La acción de auditoría no es válida.");
        if (string.IsNullOrWhiteSpace(result) || result.Length > 40) throw new DomainException("El resultado de auditoría no es válido.");
        if (screen?.Length > 160) screen = screen[..160];
        if (reason?.Length > 500) reason = reason[..500];
        if (eventCode?.Length > 64) eventCode = eventCode[..64];
        if (string.IsNullOrWhiteSpace(correlationId)) correlationId = null;
        if (correlationId?.Length > 64) correlationId = correlationId[..64];
        if (changedFieldsJson?.Length > 4000) throw new DomainException("El resumen de campos de auditoría supera el límite permitido.");
        if (changedValuesJson?.Length > 8000) throw new DomainException("Los valores auditados superan el límite permitido.");

        ActorUserId = actorUserId;
        SubjectUserId = subjectUserId;
        Action = action;
        Module = module;
        Screen = screen;
        EntityType = entityType;
        EntityId = entityId;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
        Result = result;
        Reason = reason;
        EventCode = eventCode;
        CorrelationId = correlationId;
        ChangedFieldsJson = changedFieldsJson;
        ChangedValuesJson = changedValuesJson;
    }

    public Guid? ActorUserId { get; private set; }
    public Guid? SubjectUserId { get; private set; }
    public AuditAction Action { get; private set; }
    public string Module { get; private set; } = string.Empty;
    public string? Screen { get; private set; }
    public string EntityType { get; private set; } = string.Empty;
    public Guid EntityId { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public string Result { get; private set; } = string.Empty;
    public string? Reason { get; private set; }
    public string? EventCode { get; private set; }
    public string? CorrelationId { get; private set; }
    public string? ChangedFieldsJson { get; private set; }
    public string? ChangedValuesJson { get; private set; }
}
