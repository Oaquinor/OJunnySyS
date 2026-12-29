using System.Text.Json;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.HumanResources;

public sealed record StageRule(HiringStage Stage, string Requirement, int Days, bool RequireFile);
public enum StaffingStatus { Pendiente, Aprobada, Rechazada }

public sealed class StaffingRequest : TenantEntity
{
    private StaffingRequest() { }
    public StaffingRequest(Guid tenant, Guid group, Guid creator, Guid owner, string ownerName,
        DateOnly? requiredBy, string reason, string title, int slots, IReadOnlyList<StageRule> rules, bool requiresManagerApproval = false, string objective = "", IReadOnlyList<CompetencyRequirement>? competencies = null) : base(tenant)
    {
        if (group == Guid.Empty || owner == Guid.Empty || slots is < 1 or > 500)
            throw new DomainException("Revisa las plazas y el responsable.");
        (Objective, CompetenciesJson) = RecruitmentProfile.Normalize(objective, competencies);
        RequiresManagerApproval = requiresManagerApproval;
        GroupId = group;
        RequestedBy = creator;
        OwnerId = owner;
        OwnerName = Vacancy.Required(ownerName, 200);
        RequiredBy = requiredBy;
        Reason = Vacancy.Required(reason, 500);
        Title = Vacancy.Required(title, 120);
        Slots = slots;
        if (rules.Count != 4 || !rules.Select(r => (int)r.Stage).SequenceEqual(Enumerable.Range(0, 4))
            || rules.Any(r => r.Days is < 1 or > 365 || r.Requirement.Length > 200 || (r.RequireFile && string.IsNullOrWhiteSpace(r.Requirement))))
            throw new DomainException("Cada etapa requiere un plazo de 1 a 365 días. Describe el requisito si exige documento.");
        RulesJson = JsonSerializer.Serialize(rules);
    }
    public string Objective { get; private set; } = "";
    public string CompetenciesJson { get; private set; } = "[]";
    public IReadOnlyList<CompetencyRequirement> Competencies() => RecruitmentProfile.Read(CompetenciesJson);
    public Guid GroupId { get; private set; }
    public Guid RequestedBy { get; private set; }
    public Guid OwnerId { get; private set; }
    public string OwnerName { get; private set; } = "";
    public DateOnly? RequiredBy { get; private set; }

    public bool IsOverdue(DateOnly today) =>
        Status == StaffingStatus.Pendiente && RequiredBy is { } due && due != default && due < today;

    public void Reassign(Guid owner, string name, DateOnly? due, DateOnly today)
    {
        if (Status != StaffingStatus.Pendiente) throw new DomainException("La solicitud ya fue resuelta.");
        if (owner == Guid.Empty || (due != RequiredBy && due < today))
            throw new DomainException("Revisa el responsable y la nueva fecha objetivo.");
        var ownerName = Vacancy.Required(name, 200);
        if (OwnerId != owner)
        {
            ManagerApprovedBy = null;
            ManagerApprovedAtUtc = null;
            ManagerDecision = null;
        }
        OwnerId = owner;
        OwnerName = ownerName;
        RequiredBy = due;
        MarkUpdated();
    }
    public bool RequiresManagerApproval { get; private set; }
    public Guid? ManagerApprovedBy { get; private set; }
    public DateTimeOffset? ManagerApprovedAtUtc { get; private set; }
    public string? ManagerDecision { get; private set; }
    public void ApproveManager(Guid actor, string reason)
    {
        if (!RequiresManagerApproval || Status != StaffingStatus.Pendiente || ManagerApprovedBy.HasValue)
            throw new DomainException("La aprobación del responsable ya no está disponible. Actualiza la solicitud.");
        if (actor != OwnerId)
            throw new DomainException("Solo el responsable asignado puede autorizar esta solicitud.");
        var decision = Vacancy.Required(reason, 500);
        ManagerApprovedBy = actor;
        ManagerApprovedAtUtc = DateTimeOffset.UtcNow;
        ManagerDecision = decision;
        MarkUpdated();
    }
    public string Reason { get; private set; } = "";
    public string Title { get; private set; } = "";
    public int Slots { get; private set; }
    public string RulesJson { get; private set; } = "";
    public StaffingStatus Status { get; private set; }
    public string? Decision { get; private set; }
    public Guid? DecidedBy { get; private set; }
    public Guid? VacancyId { get; private set; }
    public IReadOnlyList<StageRule> Rules() => JsonSerializer.Deserialize<StageRule[]>(RulesJson)!;
    public Vacancy? Decide(Guid actor, bool accept, string reason)
    {
        if (Status != StaffingStatus.Pendiente) throw new DomainException("La solicitud ya fue resuelta.");
        if (accept && RequiresManagerApproval && (!ManagerApprovedBy.HasValue || actor == ManagerApprovedBy))
            throw new DomainException("Se requiere la aprobación del responsable y una segunda aprobación de RRHH por otra persona.");
        Decision = Vacancy.Required(reason, 500);
        DecidedBy = actor;
        Status = accept ? StaffingStatus.Aprobada : StaffingStatus.Rechazada;
        var vacancy = accept ? new Vacancy(TenantId, Title, Slots, Objective, Competencies()) : null;
        VacancyId = vacancy?.Id;
        MarkUpdated();
        return vacancy;
    }
}

public sealed class SelectionWorkflow : TenantEntity
{
    private SelectionWorkflow() { }
    public SelectionWorkflow(Vacancy vacancy, Guid author, int version, string reason, IReadOnlyList<StageRule> steps)
        : base(vacancy.TenantId)
    {
        if (steps.Count is < 4 or > 24 || !steps.Select(x => x.Stage).Distinct().SequenceEqual(
            new[] {HiringStage.Postulación, HiringStage.Entrevista, HiringStage.Evaluación, HiringStage.Oferta})
            || !steps.Select(x => x.Stage).SequenceEqual(steps.Select(x => x.Stage).Order())
            || steps.Any(x => x.Days is < 1 or > 365 || x.Requirement.Length > 200 ||
                (string.IsNullOrWhiteSpace(x.Requirement) && (x.RequireFile || steps.Count(y => y.Stage == x.Stage) > 1))))
            throw new DomainException("Revisa orden, plazos y requisitos de cada etapa.");
        VacancyId = vacancy.Id;
        Author = author;
        Version = version;
        Reason = Vacancy.Required(reason, 500);
        StepsJson = JsonSerializer.Serialize(steps);
    }
    public Guid VacancyId { get; private set; }
    public Guid Author { get; private set; }
    public int Version { get; private set; }
    public string Reason { get; private set; } = "";
    public string StepsJson { get; private set; } = "";
    public IReadOnlyList<StageRule> Steps() => JsonSerializer.Deserialize<StageRule[]>(StepsJson)!;
}

public enum EvidenceKind { Curriculum = 1, Certificate, Portfolio, Other }

public sealed class SelectionEvidence : TenantEntity
{
    private SelectionEvidence() { }
    public SelectionEvidence(Candidacy person, Guid reviewer, string comment, bool fulfilled, byte[]? file, int step, int sequence, EvidenceKind? kind = null) : base(person.TenantId)
    {
        CandidacyId = person.Id;
        Reviewer = reviewer;
        WorkflowVersion = person.WorkflowVersion;
        Step = step;
        Sequence = sequence;
        Stage = person.Stage;
        Comment = Vacancy.Required(comment, 800);
        Fulfilled = fulfilled;
        if (kind.HasValue && (file is null || !Enum.IsDefined(kind.Value)))
            throw new DomainException("Selecciona un tipo de documento válido.");
        Kind = kind;
        ProtectedFile = file;
    }
    public Guid CandidacyId { get; private set; }
    public int WorkflowVersion { get; private set; }
    public int Step { get; private set; }
    public int Sequence { get; private set; }
    public Guid Reviewer { get; private set; }
    public HiringStage Stage { get; private set; }
    public string Comment { get; private set; } = "";
    public bool Fulfilled { get; private set; }
    public EvidenceKind? Kind { get; private set; }
    public byte[]? ProtectedFile { get; private set; }
}
