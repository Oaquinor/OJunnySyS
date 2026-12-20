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
    public decimal Gross => DailyRate * Days + Bonus;
    public decimal Net => Gross - Deduction;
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
