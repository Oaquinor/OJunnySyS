using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Cooperatives;

public enum CooperativeMovementKind { Deposit, Withdrawal }
public enum CooperativeDocumentStatus { Draft, Confirmed, Cancelled }
public enum CooperativeLoanStatus { Draft, Submitted, Cancelled, ReviewedFavorable, ReviewedUnfavorable }

public static class CooperativeRules
{
    public static string Text(string? value, int max, string label)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text) || text.Length > max) throw new DomainException($"Indica {label} (máximo {max} caracteres).");
        return text;
    }
    public static string Currency(string value)
    {
        var code = Text(value, 3, "una moneda de tres letras").ToUpperInvariant();
        if (code.Length != 3 || code.Any(c => c is < 'A' or > 'Z')) throw new DomainException("La moneda debe tener tres letras.");
        return code;
    }
    public static decimal Amount(decimal value)
    {
        if (value <= 0 || value > 999999999999.99m || value != decimal.Round(value, 2))
            throw new DomainException("El importe debe ser positivo, con hasta dos decimales y dentro del límite permitido.");
        return value;
    }
    public static void Revision(long actual, long expected)
    {
        if (expected < 0 || actual != expected) throw new ConcurrencyConflictException("El registro cambió. Actualiza antes de continuar.");
        if (actual == long.MaxValue) throw new DomainException("El registro alcanzó el límite de revisiones.");
    }
    public static Guid Actor(Guid value) => value != Guid.Empty ? value : throw new DomainException("Inicia sesión para continuar.");
}

public sealed class CooperativeMember : TenantEntity
{
    private CooperativeMember() { }
    public CooperativeMember(Guid tenantId, Guid customerId, string code, string? employer, Guid? costCenterId) : base(tenantId)
    {
        if (customerId == Guid.Empty) throw new DomainException("Selecciona un cliente de esta empresa.");
        CustomerId = customerId;
        Code = CooperativeRules.Text(code, 32, "el código del afiliado").ToUpperInvariant();
        Employer = string.IsNullOrWhiteSpace(employer) ? null : CooperativeRules.Text(employer, 120, "el patrono");
        CostCenterId = costCenterId;
    }
    public Guid CustomerId { get; private set; }
    public string Code { get; private set; } = "";
    public string? Employer { get; private set; }
    public Guid? CostCenterId { get; private set; }
}

public sealed class CooperativeAccount : TenantEntity
{
    private CooperativeAccount() { }
    public CooperativeAccount(Guid tenantId, Guid memberId, string code, string currency) : base(tenantId)
    {
        if (memberId == Guid.Empty) throw new DomainException("Selecciona un afiliado.");
        MemberId = memberId;
        Code = CooperativeRules.Text(code, 32, "el código de cuenta").ToUpperInvariant();
        Currency = CooperativeRules.Currency(currency);
    }
    public Guid MemberId { get; private set; }
    public string Code { get; private set; } = "";
    public string Currency { get; private set; } = "";
    public decimal Balance { get; private set; }
    public long Revision { get; private set; }
    public void Apply(CooperativeMovement movement, Guid actor, long expectedAccountRevision, long expectedMovementRevision, DateTimeOffset now)
    {
        CooperativeRules.Revision(Revision, expectedAccountRevision);
        if (movement.TenantId != TenantId || movement.AccountId != Id) throw new DomainException("El movimiento no pertenece a esta cuenta.");
        var amount = CooperativeRules.Amount(movement.Amount);
        var balance = Balance + (movement.Kind == CooperativeMovementKind.Deposit ? amount : -amount);
        if (balance < 0) throw new DomainException("Saldo insuficiente: confirma primero los depósitos o reduce el retiro.");
        if (balance > 999999999999.99m) throw new DomainException("El saldo supera el límite permitido.");
        movement.Confirm(actor, expectedMovementRevision, now);
        Balance = balance;
        Revision++;
        MarkUpdated();
    }
}

public sealed class CooperativeMovement : TenantEntity
{
    private CooperativeMovement() { }
    public CooperativeMovement(Guid tenantId, Guid accountId, Guid requestId, CooperativeMovementKind kind, decimal amount,
        DateOnly occurredOn, string reference, Guid actor) : base(tenantId)
    {
        if (accountId == Guid.Empty || requestId == Guid.Empty) throw new DomainException("La cuenta y el identificador de solicitud son obligatorios.");
        if (!Enum.IsDefined(kind)) throw new DomainException("Selecciona depósito o retiro.");
        if (occurredOn == default) throw new DomainException("La fecha es obligatoria.");
        AccountId = accountId; RequestId = requestId; Kind = kind; Amount = CooperativeRules.Amount(amount);
        OccurredOn = occurredOn; Reference = CooperativeRules.Text(reference, 160, "la referencia del soporte");
        CreatedBy = CooperativeRules.Actor(actor);
    }
    public Guid AccountId { get; private set; }
    public Guid RequestId { get; private set; }
    public CooperativeMovementKind Kind { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly OccurredOn { get; private set; }
    public string Reference { get; private set; } = "";
    public Guid CreatedBy { get; private set; }
    public Guid? ConfirmedBy { get; private set; }
    public DateTimeOffset? ConfirmedAtUtc { get; private set; }
    public CooperativeDocumentStatus Status { get; private set; }
    public long Revision { get; private set; }
    public void Confirm(Guid actor, long expectedRevision, DateTimeOffset now)
    {
        CooperativeRules.Revision(Revision, expectedRevision);
        CooperativeRules.Actor(actor);
        if (Status != CooperativeDocumentStatus.Draft) throw new DomainException("Solo se puede confirmar un borrador.");
        if (actor == CreatedBy) throw new DomainException("La confirmación debe realizarla otra persona autorizada.");
        ConfirmedBy = actor; ConfirmedAtUtc = now.ToUniversalTime(); Status = CooperativeDocumentStatus.Confirmed; Revision++; MarkUpdated();
    }
    public void Cancel(long expectedRevision)
    {
        CooperativeRules.Revision(Revision, expectedRevision);
        if (Status != CooperativeDocumentStatus.Draft) throw new DomainException("Solo se puede cancelar un borrador. Los confirmados conservan su historial.");
        Status = CooperativeDocumentStatus.Cancelled; Revision++; MarkUpdated();
    }
}

/// <summary>A request only: no interest, installments, disbursement, payroll deduction or journal entry is inferred.</summary>
public sealed class CooperativeLoanRequest : TenantEntity
{
    private CooperativeLoanRequest() { }
    public CooperativeLoanRequest(Guid tenantId, Guid memberId, Guid requestId, decimal principal, string currency, string purpose, Guid actor) : base(tenantId)
    {
        if (memberId == Guid.Empty || requestId == Guid.Empty) throw new DomainException("Selecciona un afiliado e identificador de solicitud.");
        MemberId = memberId; RequestId = requestId; Principal = CooperativeRules.Amount(principal);
        Currency = CooperativeRules.Currency(currency); Purpose = CooperativeRules.Text(purpose, 500, "el propósito del préstamo");
        CreatedBy = CooperativeRules.Actor(actor);
    }
    public Guid MemberId { get; private set; }
    public Guid RequestId { get; private set; }
    public decimal Principal { get; private set; }
    public string Currency { get; private set; } = "";
    public string Purpose { get; private set; } = "";
    public Guid CreatedBy { get; private set; }
    public CooperativeLoanStatus Status { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTimeOffset? ReviewedAtUtc { get; private set; }
    public string? ReviewReason { get; private set; }
    public string? ReviewEvidence { get; private set; }
    public long Revision { get; private set; }
    public void Submit(long expectedRevision)
    {
        CooperativeRules.Revision(Revision, expectedRevision);
        if (Status != CooperativeLoanStatus.Draft) throw new DomainException("La solicitud ya no es un borrador.");
        Status = CooperativeLoanStatus.Submitted; Revision++; MarkUpdated();
    }
    public void Review(Guid actor, bool favorable, string reason, string evidence, long expectedRevision, DateTimeOffset now)
    {
        CooperativeRules.Revision(Revision, expectedRevision);
        CooperativeRules.Actor(actor);
        if (Status != CooperativeLoanStatus.Submitted) throw new DomainException("Solo se puede dictaminar una solicitud enviada a revisión.");
        if (actor == CreatedBy) throw new DomainException("El dictamen debe registrarlo otra persona autorizada.");
        var validatedReason = CooperativeRules.Text(reason, 500, "el motivo del dictamen");
        var validatedEvidence = CooperativeRules.Text(evidence, 160, "la referencia del soporte revisado");
        ReviewedBy = actor;
        ReviewedAtUtc = now.ToUniversalTime();
        ReviewReason = validatedReason;
        ReviewEvidence = validatedEvidence;
        Status = favorable ? CooperativeLoanStatus.ReviewedFavorable : CooperativeLoanStatus.ReviewedUnfavorable;
        Revision++; MarkUpdated();
    }
    public void Cancel(long expectedRevision)
    {
        CooperativeRules.Revision(Revision, expectedRevision);
        if (Status is not (CooperativeLoanStatus.Draft or CooperativeLoanStatus.Submitted)) throw new DomainException("Solo se puede cancelar una solicitud pendiente, no un dictamen registrado.");
        Status = CooperativeLoanStatus.Cancelled; Revision++; MarkUpdated();
    }
}

public sealed class CooperativeMemberBankAccount : TenantEntity
{
    private CooperativeMemberBankAccount() { }
    public CooperativeMemberBankAccount(Guid tenantId, Guid memberId, string bank, string protectedNumber, string lastFour) : base(tenantId)
    {
        if (memberId == Guid.Empty || lastFour.Length != 4) throw new DomainException("La cuenta bancaria no es válida.");
        MemberId = memberId; Bank = CooperativeRules.Text(bank, 100, "el banco");
        ProtectedNumber = CooperativeRules.Text(protectedNumber, 2000, "la cuenta protegida"); LastFour = lastFour;
    }
    public Guid MemberId { get; private set; }
    public string Bank { get; private set; } = "";
    public string ProtectedNumber { get; private set; } = "";
    public string LastFour { get; private set; } = "";
}
