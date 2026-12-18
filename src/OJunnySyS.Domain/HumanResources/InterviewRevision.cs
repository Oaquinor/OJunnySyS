using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.HumanResources;

public enum InterviewAction { Programada, Reprogramada, Cancelada, Realizada }

public sealed class InterviewRevision : TenantEntity
{
    private InterviewRevision() { }
    public InterviewRevision(Candidacy candidate, Guid actor, InterviewRevision? last, InterviewAction action,
        DateTimeOffset scheduledUtc, string zone, Guid interviewer, string name, string reason) : base(candidate.TenantId)
    {
        if (candidate.Stage != HiringStage.Entrevista || actor == Guid.Empty || interviewer == Guid.Empty ||
            last is not null && last.CandidacyId != candidate.Id)
            throw new DomainException("La entrevista no corresponde a la candidatura activa.");
        var active = last?.Action is InterviewAction.Programada or InterviewAction.Reprogramada;
        if (!Enum.IsDefined(action) || last?.Action == InterviewAction.Realizada ||
            active == (action == InterviewAction.Programada))
            throw new DomainException("Esa acción ya no corresponde a la entrevista.");
        if (action == InterviewAction.Reprogramada && last?.ScheduledUtc == scheduledUtc && last.InterviewerId == interviewer)
            throw new DomainException("Cambia la hora o el entrevistador para reprogramar.");
        if (action is InterviewAction.Cancelada or InterviewAction.Realizada &&
            (last?.ScheduledUtc != scheduledUtc || last.InterviewerId != interviewer))
            throw new DomainException("La cita original cambió.");
        CandidacyId = candidate.Id;
        ActorId = actor;
        Sequence = (last?.Sequence ?? 0) + 1;
        Action = action;
        ScheduledUtc = scheduledUtc.ToUniversalTime();
        TimeZoneId = Vacancy.Required(zone, 120);
        InterviewerId = interviewer;
        InterviewerName = Vacancy.Required(name, 200);
        Reason = Vacancy.Required(reason, 600);
    }
    public Guid CandidacyId { get; private set; }
    public Guid ActorId { get; private set; }
    public int Sequence { get; private set; }
    public InterviewAction Action { get; private set; }
    public DateTimeOffset ScheduledUtc { get; private set; }
    public string TimeZoneId { get; private set; } = "";
    public Guid InterviewerId { get; private set; }
    public string InterviewerName { get; private set; } = "";
    public string Reason { get; private set; } = "";
}
