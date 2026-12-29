using OJunnySyS.Domain.HumanResources;
namespace OJunnySyS.Web.Presentation;

public sealed class RecruitmentProfileInput
{
    public string Objective { get; set; } = "";
    public List<RecruitmentCompetencyInput> Competencies { get; } = [];
    public IReadOnlyList<CompetencyRequirement> Requirements() => Competencies.Select(x => new CompetencyRequirement(x.Name, x.Level)).ToArray();
}
public sealed class RecruitmentCompetencyInput
{
    public string Name { get; set; } = "";
    public CompetencyLevel Level { get; set; } = CompetencyLevel.Intermedio;
}
