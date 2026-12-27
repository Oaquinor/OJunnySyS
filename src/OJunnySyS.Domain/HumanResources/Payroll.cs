using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.HumanResources;

public sealed class PayrollEmployee : TenantEntity
{
    private PayrollEmployee() { }
    public PayrollEmployee(Guid tenant, string code, string name, decimal rate) : base(tenant)
    {
        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        if (Code.Length is < 1 or > 24 || Name.Length is < 2 or > 120)
            throw new DomainException("Revisa el código y el nombre del empleado.");
        PayrollAccrual.ValidateMoney(rate);
        if (rate == 0) throw new DomainException("La tarifa diaria debe ser positiva.");
        DailyRate = rate;
    }
    public string Code { get; private set; } = "";
    public string Name { get; private set; } = "";
    public decimal DailyRate { get; private set; }
}

public enum PayrollStage { Calculated, Reviewed, Posted }

public enum PayrollAdjustmentType { Earning, Deduction }

public sealed class PayrollAccrual : TenantEntity
{
    private PayrollAccrual() { }
    public PayrollAccrual(PayrollEmployee employee, DateOnly from, DateOnly to, int days,
        decimal bonus, decimal deduction, Guid actor) : base(employee.TenantId)
    {
        if (actor == Guid.Empty || from == default || to < from || days < 1 || days > to.DayNumber - from.DayNumber + 1)
            throw new DomainException("Revisa las fechas y la cantidad de días trabajados.");
        ValidateMoney(bonus);
        ValidateMoney(deduction);
        EmployeeId = employee.Id;
        DailyRate = employee.DailyRate;
        StartsOn = from;
        EndsOn = to;
        Days = days;
        Bonus = bonus;
        Deduction = deduction;
        ValidateMoney(Gross);
        if (Net <= 0) throw new DomainException("El neto debe ser positivo.");
        PreparedBy = actor;
    }
    internal static void ValidateMoney(decimal value)
    {
        if (value < 0 || value > 999999999999.99m || decimal.Round(value, 2) != value)
            throw new DomainException("Indica importes no negativos con hasta dos decimales.");
    }
    public Guid EmployeeId { get; private set; }
    public DateOnly StartsOn { get; private set; }
    public DateOnly EndsOn { get; private set; }
    public decimal DailyRate { get; private set; }
    public int Days { get; private set; }
    public decimal Bonus { get; private set; }
    public decimal Deduction { get; private set; }
    public ICollection<PayrollAdjustment> Adjustments { get; private set; } = new List<PayrollAdjustment>();
    public decimal AdditionalEarnings => Adjustments.Where(x => x.Type == PayrollAdjustmentType.Earning).Sum(x => x.Amount);
    public decimal AdditionalDeductions => Adjustments.Where(x => x.Type == PayrollAdjustmentType.Deduction).Sum(x => x.Amount);
    public decimal TotalDeduction => Deduction + AdditionalDeductions;
    public decimal Gross => DailyRate * Days + Bonus + AdditionalEarnings;
    public decimal Net => Gross - TotalDeduction;

    public void AddAdjustment(PayrollAdjustmentType type, string description, decimal amount)
    {
        if (Stage != PayrollStage.Calculated)
            throw new DomainException("Los ajustes solo se agregan antes de confirmar la revisión.");
        var adjustment = new PayrollAdjustment(this, type, description, amount);
        ValidateMoney(AdditionalEarnings + (type == PayrollAdjustmentType.Earning ? amount : 0));
        ValidateMoney(TotalDeduction + (type == PayrollAdjustmentType.Deduction ? amount : 0));
        ValidateMoney(Gross + (type == PayrollAdjustmentType.Earning ? amount : 0));
        if (Net + (type == PayrollAdjustmentType.Earning ? amount : -amount) <= 0)
            throw new DomainException("El neto debe ser positivo.");
        Adjustments.Add(adjustment);
        MarkUpdated();
    }
    public string DraftToken()
    {
        var snapshot = System.Text.Json.JsonSerializer.Serialize(new
        {
            Id, EmployeeId, StartsOn, EndsOn, DailyRate, Days, Bonus, Deduction, Stage, PreparedBy,
            Adjustments = Adjustments.OrderBy(x => x.Id).Select(x => new { x.Id, x.Type, x.Description, x.Amount })
        });
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(snapshot)));
    }

    public void RequireDraft(string expectedToken)
    {
        if (Stage != PayrollStage.Calculated || !string.Equals(DraftToken(), expectedToken, StringComparison.Ordinal))
            throw new ConcurrencyConflictException("El cálculo cambió o ya fue revisado. Actualiza la nómina.");
    }

    public void ReplaceDraft(PayrollAccrual candidate, string expectedToken)
    {
        RequireDraft(expectedToken);
        if (candidate.TenantId != TenantId || candidate.EmployeeId != EmployeeId ||
            candidate.Stage != PayrollStage.Calculated || candidate.DailyRate != DailyRate)
            throw new DomainException("La corrección debe conservar el empleado y la tarifa original.");
        var replacements = candidate.Adjustments.Select(x => new PayrollAdjustment(this, x.Type, x.Description, x.Amount)).ToArray();
        StartsOn = candidate.StartsOn;
        EndsOn = candidate.EndsOn;
        Days = candidate.Days;
        Bonus = candidate.Bonus;
        Deduction = candidate.Deduction;
        PreparedBy = candidate.PreparedBy;
        Adjustments.Clear();
        foreach (var adjustment in replacements) Adjustments.Add(adjustment);
        MarkUpdated();
    }

    public Guid PreparedBy { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public Guid? JournalId { get; private set; }
    public PayrollStage Stage { get; private set; }
    public void Review(Guid actor, DateTimeOffset now)
    {
        if (actor == Guid.Empty || Stage != PayrollStage.Calculated)
            throw new DomainException("Solo se revisan cálculos pendientes.");
        ReviewedBy = actor;
        ReviewedAt = now;
        Stage = PayrollStage.Reviewed;
        MarkUpdated();
    }
    public void Post(Guid journalId)
    {
        if (journalId == Guid.Empty || Stage != PayrollStage.Reviewed)
            throw new DomainException("Revisa la nómina antes de contabilizar.");
        JournalId = journalId;
        Stage = PayrollStage.Posted;
        MarkUpdated();
    }
}


public sealed class PayrollAdjustment : TenantEntity
{
    private PayrollAdjustment() { }

    internal PayrollAdjustment(PayrollAccrual period, PayrollAdjustmentType type, string description, decimal amount)
        : base(period.TenantId)
    {
        if (!Enum.IsDefined(type)) throw new DomainException("Selecciona si el ajuste es un ingreso o una deducción.");
        var label = description?.Trim() ?? "";
        if (label.Length is < 2 or > 120) throw new DomainException("Describe el ajuste con entre 2 y 120 caracteres.");
        PayrollAccrual.ValidateMoney(amount);
        if (amount <= 0) throw new DomainException("El importe del concepto debe ser mayor que cero.");
        PayrollAccrualId = period.Id;
        Type = type;
        Description = label;
        Amount = amount;
    }

    public Guid PayrollAccrualId { get; private set; }
    public PayrollAdjustmentType Type { get; private set; }
    public string Description { get; private set; } = "";
    public decimal Amount { get; private set; }
}
