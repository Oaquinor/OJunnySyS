using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Audit;

/// <summary>Append-only record for privileged platform access that spans tenant boundaries.</summary>
public sealed class PlatformAuditEvent : Entity
{
    private PlatformAuditEvent() { }

    public PlatformAuditEvent(Guid actorUserId, string eventCode, string resourceType,
        DateTimeOffset occurredAtUtc, string? correlationId) 
    {
        if (actorUserId == Guid.Empty) throw new DomainException("El usuario de auditoría no es válido.");
        if (string.IsNullOrWhiteSpace(eventCode) || eventCode.Length > 64) throw new DomainException("El evento de auditoría de plataforma no es válido.");
        if (string.IsNullOrWhiteSpace(resourceType) || resourceType.Length > 120) throw new DomainException("El recurso de auditoría de plataforma no es válido.");

        ActorUserId = actorUserId;
        EventCode = eventCode;
        ResourceType = resourceType;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
        CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId[..Math.Min(correlationId.Length, 64)];
    }

    public Guid ActorUserId { get; private set; }
    public string EventCode { get; private set; } = string.Empty;
    public string ResourceType { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public string? CorrelationId { get; private set; }
}
