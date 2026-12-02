using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Accounting;

public enum ExpenseRecurrence { Monthly = 1, Quarterly = 2, Yearly = 3 }

/// <summary>A tenant-scoped template that creates reviewable due items, never accounting entries by itself.</summary>
public sealed class RecurringExpenseSchedule : TenantEntity
{
    private RecurringExpenseSchedule() { }

    public RecurringExpenseSchedule(Guid tenantId, string name, string description, Guid? supplierId,
        Guid? taxProfileId, decimal subtotal, Guid expenseAccountId, Guid paymentMethodId,
        Guid? costCenterId, ExpenseRecurrence recurrence, DateOnly startsOn, DateOnly? endsOn)
        : base(tenantId)
    {
        Set(name, description, supplierId, taxProfileId, subtotal, expenseAccountId, paymentMethodId,
            costCenterId, recurrence, startsOn, endsOn);
        NextDueOn = startsOn;
        IsActive = true;
    }

    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public Guid? SupplierId { get; private set; }
    public Guid? TaxProfileId { get; private set; }
    public decimal Subtotal { get; private set; }
    public Guid ExpenseAccountId { get; private set; }
    public Guid PaymentMethodId { get; private set; }
    public Guid? CostCenterId { get; private set; }
    public ExpenseRecurrence Recurrence { get; private set; }
    public DateOnly StartsOn { get; private set; }
    public DateOnly? EndsOn { get; private set; }
    public DateOnly NextDueOn { get; private set; }
    public bool IsActive { get; private set; }
    public long Revision { get; private set; } = 1;

    public void Update(long expectedRevision, string name, string description, Guid? supplierId,
        Guid? taxProfileId, decimal subtotal, Guid expenseAccountId, Guid paymentMethodId,
        Guid? costCenterId, ExpenseRecurrence recurrence, DateOnly startsOn, DateOnly? endsOn)
    {
        if (expectedRevision != Revision) throw new ConcurrencyConflictException("El gasto recurrente cambió. Actualiza la página e inténtalo de nuevo.");
        if (startsOn != StartsOn) throw new DomainException("La fecha inicial de un gasto recurrente no se puede cambiar después de crearlo.");
        Set(name, description, supplierId, taxProfileId, subtotal, expenseAccountId, paymentMethodId,
            costCenterId, recurrence, startsOn, endsOn);
        if (EndsOn is { } end && NextDueOn > end) IsActive = false;
        Revision++; MarkUpdated();
    }

    public void SetActive(bool active, long expectedRevision)
    {
        if (expectedRevision != Revision) throw new ConcurrencyConflictException("El gasto recurrente cambió. Actualiza la página e inténtalo de nuevo.");
        if (active && EndsOn is { } end && NextDueOn > end) throw new DomainException("La vigencia de esta programación ya terminó.");
        IsActive = active; Revision++; MarkUpdated();
    }

    public void Advance()
    {
        var months = Recurrence switch { ExpenseRecurrence.Monthly => 1, ExpenseRecurrence.Quarterly => 3, ExpenseRecurrence.Yearly => 12, _ => throw new DomainException("La frecuencia del gasto recurrente no es válida.") };
        var elapsedMonths = (NextDueOn.Year - StartsOn.Year) * 12 + NextDueOn.Month - StartsOn.Month;
        NextDueOn = StartsOn.AddMonths(elapsedMonths + months);
        if (EndsOn is { } endsOn && NextDueOn > endsOn) IsActive = false;
        Revision++; MarkUpdated();
    }

    private void Set(string name, string description, Guid? supplierId, Guid? taxProfileId,
        decimal subtotal, Guid expenseAccountId, Guid paymentMethodId, Guid? costCenterId,
        ExpenseRecurrence recurrence, DateOnly startsOn, DateOnly? endsOn)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length is < 3 or > 120) throw new DomainException("El nombre debe tener entre 3 y 120 caracteres.");
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length is < 3 or > 240) throw new DomainException("El concepto debe tener entre 3 y 240 caracteres.");
        if (supplierId == Guid.Empty || taxProfileId == Guid.Empty || costCenterId == Guid.Empty || expenseAccountId == Guid.Empty || paymentMethodId == Guid.Empty) throw new DomainException("Hay referencias incompletas en el gasto recurrente.");
        if (subtotal is <= 0m or > 999999999999.99m || subtotal != decimal.Round(subtotal, 2, MidpointRounding.AwayFromZero)) throw new DomainException("El monto debe ser positivo y tener hasta dos decimales.");
        if (!Enum.IsDefined(recurrence) || startsOn == default || (endsOn is { } end && end < startsOn)) throw new DomainException("La frecuencia o vigencia del gasto recurrente no es válida.");
        Name = name.Trim(); Description = description.Trim(); SupplierId = supplierId; TaxProfileId = taxProfileId;
        Subtotal = subtotal; ExpenseAccountId = expenseAccountId; PaymentMethodId = paymentMethodId; CostCenterId = costCenterId;
        Recurrence = recurrence; StartsOn = startsOn; EndsOn = endsOn;
    }
}

public sealed class RecurringExpenseOccurrence : TenantEntity
{
    private RecurringExpenseOccurrence() { }
    public RecurringExpenseOccurrence(Guid tenantId, Guid scheduleId, DateOnly dueOn) : base(tenantId)
    {
        if (scheduleId == Guid.Empty || dueOn == default) throw new DomainException("La ocurrencia recurrente no está completa.");
        ScheduleId = scheduleId; DueOn = dueOn;
    }
    public Guid ScheduleId { get; private set; }
    public RecurringExpenseSchedule Schedule { get; private set; } = null!;
    public DateOnly DueOn { get; private set; }
    public DateTimeOffset? ResolvedAtUtc { get; private set; }
    public string? Resolution { get; private set; }
    public Guid? ExpenseId { get; private set; }
    public bool IsPending => ResolvedAtUtc is null;
    public void Resolve(string resolution, Guid? expenseId = null)
    {
        if (!IsPending) throw new DomainException("Este vencimiento ya fue resuelto.");
        if (resolution is not ("paid" or "skipped")) throw new DomainException("La resolución no es válida.");
        if ((resolution == "paid") != expenseId.HasValue) throw new DomainException("La ocurrencia pagada debe enlazarse al gasto registrado.");
        Resolution = resolution; ExpenseId = expenseId; ResolvedAtUtc = DateTimeOffset.UtcNow; MarkUpdated();
    }
}
