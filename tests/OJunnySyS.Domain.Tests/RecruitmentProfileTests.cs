using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.HumanResources;
namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class RecruitmentProfileTests
{
    [TestMethod]
    public void ApprovedVacancyKeepsAnIndependentSnapshotOfJobRequirements()
    {
        var competencies = new List<CompetencyRequirement> { new(" Análisis de problemas ", CompetencyLevel.Avanzado) };
        var request = new StaffingRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Responsable", null,
            "Necesidad del área", "Analista", 2, Enum.GetValues<HiringStage>().Take(4).Select(x => new StageRule(x, "", 5, false)).ToArray(),
            requiresManagerApproval: true, objective: " Analizar procesos ", competencies: competencies);
        competencies.Clear();
        request.ApproveManager(request.OwnerId, "Necesidad confirmada");
        var job = request.Decide(Guid.NewGuid(), true, "Autorizada")!;
        Assert.AreEqual("Analizar procesos", job.Objective);
        Assert.AreEqual(1, job.Competencies().Count);
        Assert.AreEqual("Análisis de problemas", job.Competencies()[0].Name);
        Assert.AreEqual(CompetencyLevel.Avanzado, job.Competencies()[0].Level);
        Assert.AreEqual(request.CompetenciesJson, job.CompetenciesJson);
    }
    [TestMethod]
    public void RejectsDuplicateOrInvalidCompetenciesAndExcessiveObjective()
    {
        Assert.ThrowsExactly<DomainException>(() => RecruitmentProfile.Normalize(new string('x', 2001), []));
        Assert.ThrowsExactly<DomainException>(() => RecruitmentProfile.Normalize("", [new("Gestión", CompetencyLevel.Básico), new(" gestión ", CompetencyLevel.Intermedio)]));
        Assert.ThrowsExactly<DomainException>(() => RecruitmentProfile.Normalize("", [new("", CompetencyLevel.Básico)]));
        Assert.ThrowsExactly<DomainException>(() => RecruitmentProfile.Normalize("", [new("Gestión", (CompetencyLevel)99)]));
        Assert.ThrowsExactly<DomainException>(() => RecruitmentProfile.Normalize("", Enumerable.Range(0,21).Select(i => new CompetencyRequirement("Competencia " + i, CompetencyLevel.Básico)).ToArray()));
    }
    [TestMethod]
    public void LegacyVacanciesWithoutAProfileRemainReadable()
    {
        var job = new Vacancy(Guid.NewGuid(), "Auxiliar", 1);
        Assert.AreEqual("", job.Objective);
        Assert.AreEqual(0, job.Competencies().Count);
    }
}
