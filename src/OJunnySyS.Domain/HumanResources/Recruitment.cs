using System.ComponentModel.DataAnnotations;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.HumanResources;

public enum HiringStage { Postulación, Entrevista, Evaluación, Oferta, Contratación, Descartada }

public sealed class Vacancy : TenantEntity
{
    private Vacancy() { }
    public Vacancy(Guid tenantId, string title, int slots, string objective = "", IReadOnlyList<CompetencyRequirement>? competencies = null) : base(tenantId)
    {
        (Objective, CompetenciesJson) = RecruitmentProfile.Normalize(objective, competencies);
        Title = Required(title, 120);
        Slots = slots is >= 1 and <= 500 ? slots : throw new DomainException("Indica entre 1 y 500 plazas.");
    }
    public string Objective { get; private set; } = "";
    public string CompetenciesJson { get; private set; } = "[]";
    public IReadOnlyList<CompetencyRequirement> Competencies() => RecruitmentProfile.Read(CompetenciesJson);
    public string Title { get; private set; } = "";
    public int Slots { get; private set; }
    public int Filled { get; private set; }
    public void Fill()
    {
        if (Filled >= Slots) throw new DomainException("No quedan plazas disponibles.");
        Filled++;
        MarkUpdated();
    }
    internal static string Required(string value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= limit ? value.Trim()
        : throw new DomainException($"Completa el campo con un máximo de {limit} caracteres.");
}

public sealed class Candidacy : TenantEntity
{
    private Candidacy() { }
    public Candidacy(Vacancy vacancy, string name, string email) : base(vacancy.TenantId)
    {
        if (vacancy.Filled >= vacancy.Slots) throw new DomainException("Vacante cubierta.");
        VacancyId = vacancy.Id;
        Name = Vacancy.Required(name, 120);
        Email = Vacancy.Required(email, 200).ToLowerInvariant();
        if (!new EmailAddressAttribute().IsValid(Email)) throw new DomainException("Correo no válido.");
    }
    public Guid VacancyId { get; private set; }
    public string Name { get; private set; } = "";
    public string Email { get; private set; } = "";
    public HiringStage Stage { get; private set; }
    public int WorkflowVersion { get; private set; }
    public void UseWorkflow(int version)
    {
        if (version <= WorkflowVersion || Stage >= HiringStage.Contratación)
            throw new DomainException("El flujo no está disponible para esta candidatura.");
        WorkflowVersion = version;
        MarkUpdated();
    }
    public Guid? DraftId { get; private set; }
    public HiringEvent Advance(Guid actor, HiringStage expected, HiringStage next, string note, EmployeeDraft? draft)
    {
        if (Stage != expected || Stage >= HiringStage.Contratación ||
            (next != HiringStage.Descartada && (int)next != (int)Stage + 1))
            throw new DomainException("La etapa cambió o la transición no es válida. Actualiza la candidatura.");
        if (next == HiringStage.Contratación)
        {
            if (draft is null || draft.TenantId != TenantId || draft.Email != Email)
                throw new DomainException("El borrador no corresponde a esta candidatura.");
            DraftId = draft.Id;
        }
        var entry = new HiringEvent(this, actor, next, note);
        Stage = next;
        MarkUpdated();
        return entry;
    }
}

public sealed class HiringEvent : TenantEntity
{
    private HiringEvent() { }
    public HiringEvent(Candidacy candidate, Guid actor, HiringStage stage, string note) : base(candidate.TenantId)
    {
        CandidacyId = candidate.Id;
        ActorId = actor;
        Stage = stage;
        Note = Vacancy.Required(note, 600);
    }
    public Guid CandidacyId { get; private set; }
    public Guid ActorId { get; private set; }
    public HiringStage Stage { get; private set; }
    public string Note { get; private set; } = "";
}

public sealed class EmployeeDraft : TenantEntity
{
    private EmployeeDraft() { }
    public EmployeeDraft(Candidacy application) : base(application.TenantId)
    {
        Name = application.Name;
        Email = application.Email;
    }
    public string Name { get; private set; } = "";
    public string Email { get; private set; } = "";
}
