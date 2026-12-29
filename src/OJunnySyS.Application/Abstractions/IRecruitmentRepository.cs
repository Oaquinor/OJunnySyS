using OJunnySyS.Domain.HumanResources;

namespace OJunnySyS.Application.Abstractions;

public sealed record Interviewer(Guid Id, string Name);
public sealed record InterviewCommand(Guid CandidateId, int ExpectedSequence, InterviewAction Action,
    DateTime LocalTime, Guid InterviewerId, string Reason);

public sealed record RequestedPosition(string Title, int Slots, string Objective = "", IReadOnlyList<CompetencyRequirement>? Competencies = null);
public sealed record StaffingCommand(Guid Group, Guid Owner, DateOnly? RequiredBy, string Reason,
    IReadOnlyList<RequestedPosition> Positions, IReadOnlyList<StageRule> Rules);
public sealed record EvidenceSummary(Guid Id, Guid CandidacyId, HiringStage Stage, string Comment,
    bool Fulfilled, Guid Reviewer, DateTimeOffset Recorded, bool HasFile, int WorkflowVersion, int Step, int Sequence, EvidenceKind? Kind = null);
public sealed record RecruitmentBoard(IReadOnlyList<Vacancy> Vacancies, IReadOnlyList<Candidacy> Candidates,
    IReadOnlyList<HiringEvent> History, IReadOnlyList<EmployeeDraft> Drafts, bool CanHire, bool CanManage, bool CanReadDrafts, string TimeZoneId,
    IReadOnlyList<Interviewer> Interviewers, IReadOnlyList<InterviewRevision> Agenda,
    IReadOnlyList<StaffingRequest> Requests, IReadOnlyList<EvidenceSummary> Evidence, IReadOnlyList<SelectionWorkflow> Workflows)
{
    public Guid ActorId { get; init; }
    public IReadOnlyList<StageRule> RulesFor(Guid vacancy, int version) => version == 0
        ? Requests.FirstOrDefault(x => x.VacancyId == vacancy)?.Rules()
          ?? Enum.GetValues<HiringStage>().Take(4).Select(x => new StageRule(x, "", 5, false)).ToArray()
        : Workflows.Single(x => x.VacancyId == vacancy && x.Version == version).Steps();
    public int Latest(Guid vacancy) => Workflows.Where(x => x.VacancyId == vacancy).Select(x => x.Version).DefaultIfEmpty().Max();
    public int NextStep(Candidacy person)
    {
        var rules = RulesFor(person.VacancyId, person.WorkflowVersion).Where(x => x.Stage == person.Stage).ToArray();
        for (int i = 0; i < rules.Length; i++)
        {
            var entry = Evidence.FirstOrDefault(x => x.CandidacyId == person.Id && x.Stage == person.Stage &&
                x.WorkflowVersion == person.WorkflowVersion && x.Step == i);
            if (entry == null || !entry.Fulfilled || (rules[i].RequireFile && !entry.HasFile)) return i;
        }
        return Math.Max(0, rules.Length - 1);
    }
}

public interface IRecruitmentRepository
{
    Task<RecruitmentBoard> LoadAsync();
    Task RequestAsync(StaffingCommand request);
    Task AssignAsync(Guid request, Guid expectedOwner, DateOnly? expectedDue, Guid owner, DateOnly? due);
    Task ApproveManagerAsync(Guid request, string reason);
    Task DecideAsync(Guid request, bool accept, string reason);
    Task PublishAsync(Guid vacancy, int current, IReadOnlyList<StageRule> steps, string reason);
    Task MigrateAsync(Guid person, HiringStage stage, int version, string note);
    Task RecordAsync(Guid person, HiringStage stage, int version, int step, string comment, bool fulfilled, byte[]? pdf, EvidenceKind? kind = null);
    Task<byte[]> DownloadAsync(Guid evidence);
    Task<Vacancy?> FindVacancyAsync(Guid vacancy);
    Task<Guid> OpenAsync(string title, int slots, string objective = "", IReadOnlyList<CompetencyRequirement>? competencies = null);
    Task<Guid> ApplyAsync(Guid vacancyId, string name, string email);
    Task ScheduleAsync(InterviewCommand command);
    Task AdvanceAsync(Guid id, HiringStage expected, HiringStage next, string note);
}
