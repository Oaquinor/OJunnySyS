using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Accounting;

/// <summary>A tenant-owned month lock protecting posted accounting history.</summary>
public sealed class AccountingPeriodControl : TenantEntity
{
    private AccountingPeriodControl() { }

    public AccountingPeriodControl(Guid tenantId, DateOnly periodStart, Guid closedByUserId, string reason,
        DateTimeOffset closedAtUtc) : base(tenantId)
    {
        EnsurePeriodStart(periodStart);
        EnsureActor(closedByUserId);
        PeriodStart = periodStart;
        CloseReason = NormalizeReason(reason, "El motivo del cierre debe tener entre 10 y 500 caracteres.");
        ClosedByUserId = closedByUserId;
        ClosedAtUtc = EnsureUtc(closedAtUtc);
        IsClosed = true;
    }

    public DateOnly PeriodStart { get; private set; }
    public bool IsClosed { get; private set; }
    public Guid ClosedByUserId { get; private set; }
    public DateTimeOffset ClosedAtUtc { get; private set; }
    public string CloseReason { get; private set; } = "";
    public Guid? ReopenedByUserId { get; private set; }
    public DateTimeOffset? ReopenedAtUtc { get; private set; }
    public string? ReopenReason { get; private set; }
    public long Revision { get; private set; }

    public void Close(Guid actorId, string reason, long expectedRevision, DateTimeOffset nowUtc)
    {
        EnsureRevision(expectedRevision);
        if (IsClosed) throw new DomainException("El período ya está cerrado.");
        EnsureActor(actorId);
        IsClosed = true;
        ClosedByUserId = actorId;
        ClosedAtUtc = EnsureUtc(nowUtc);
        CloseReason = NormalizeReason(reason, "El motivo del cierre debe tener entre 10 y 500 caracteres.");
        AdvanceRevision();
    }

    public void Reopen(Guid actorId, string reason, long expectedRevision, DateTimeOffset nowUtc)
    {
        EnsureRevision(expectedRevision);
        if (!IsClosed) throw new DomainException("El período ya está abierto.");
        EnsureActor(actorId);
        IsClosed = false;
        ReopenedByUserId = actorId;
        ReopenedAtUtc = EnsureUtc(nowUtc);
        ReopenReason = NormalizeReason(reason, "El motivo de reapertura debe tener entre 10 y 500 caracteres.");
        AdvanceRevision();
    }

    private static void EnsurePeriodStart(DateOnly date)
    {
        if (date == default || date.Day != 1) throw new DomainException("El período contable debe comenzar el primer día del mes.");
    }

    private static void EnsureActor(Guid actorId)
    {
        if (actorId == Guid.Empty) throw new DomainException("El usuario responsable del cierre no es válido.");
    }

    private static string NormalizeReason(string? reason, string error)
    {
        var value = reason?.Trim() ?? "";
        if (value.Length is < 10 or > 500) throw new DomainException(error);
        return value;
    }

    private static DateTimeOffset EnsureUtc(DateTimeOffset value)
    {
        if (value == default) throw new DomainException("La fecha de la operación contable es obligatoria.");
        return value.ToUniversalTime();
    }

    private void EnsureRevision(long expectedRevision)
    {
        if (Revision != expectedRevision) throw new ConcurrencyConflictException("El período contable cambió en otra sesión. Recarga antes de continuar.");
    }

    private void AdvanceRevision() { Revision = checked(Revision + 1); MarkUpdated(); }
}
