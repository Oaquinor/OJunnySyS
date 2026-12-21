using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Education;

public sealed class TrainingCourse : TenantEntity
{
    private TrainingCourse() { }
    public TrainingCourse(Guid tenant, string title) : base(tenant)
    {
        Title = title.Trim();
        if (Title.Length is < 2 or > 120) throw new DomainException("Indica un curso de 2 a 120 caracteres.");
    }
    public string Title { get; private set; } = "";
}

public sealed class TrainingCohort : TenantEntity
{
    private TrainingCohort() { }
    public TrainingCohort(TrainingCourse course, string name, DateOnly start, DateOnly end, int capacity) : base(course.TenantId)
    {
        Name = name.Trim();
        if (Name.Length is < 1 or > 80 || start == default || end < start || capacity is < 1 or > 10000)
            throw new DomainException("Revisa el grupo, el período y el cupo (1 a 10 000).");
        CourseId = course.Id;
        Start = start;
        End = end;
        Capacity = capacity;
    }
    public Guid CourseId { get; private set; }
    public string Name { get; private set; } = "";
    public DateOnly Start { get; private set; }
    public DateOnly End { get; private set; }
    public int Capacity { get; private set; }

    public TrainingEnrollment Enroll(Guid customer, Guid actor, bool adultConfirmed, int occupied, DateOnly today)
    {
        if (End < today) throw new DomainException("La cohorte ya terminó.");
        if (!adultConfirmed || customer == Guid.Empty || actor == Guid.Empty)
            throw new DomainException("Selecciona un cliente y confirma que es mayor de edad.");
        if (occupied < 0 || occupied >= Capacity) throw new DomainException("No quedan plazas en esta cohorte.");
        return new TrainingEnrollment(this, customer, actor);
    }
}

public sealed class TrainingEnrollment : TenantEntity
{
    private TrainingEnrollment() { }
    internal TrainingEnrollment(TrainingCohort cohort, Guid customer, Guid actor) : base(cohort.TenantId)
    {
        CohortId = cohort.Id;
        CustomerId = customer;
        AdultConfirmedBy = actor;
    }
    public Guid CohortId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid AdultConfirmedBy { get; private set; }
}
