using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.HumanResources;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class GoogleFormsContactTests
{
    private static RecruitmentBoard Board(Vacancy job, bool manage = true, params Candidacy[] candidates)
        => new([job], candidates, [], [], false, manage, false, "UTC", [], [], [], [], []);

    private static GoogleFormsContact Contact(string name = "María, Sol", string email = "Sol@example.test")
        => new() { Name = name, Email = email };

    [TestMethod]
    public void PreparingOneContactDoesNotRegisterOrFillTheVacancy()
    {
        var job = new Vacancy(Guid.NewGuid(), "Analista", 1);
        var board = Board(job);
        Assert.IsNull(Contact().Check(board, job.Id, false));
        Assert.AreEqual(0, job.Filled);
        Assert.IsEmpty(board.Candidates);
    }

    [TestMethod]
    public void RejectsMissingAccessClosedOrChangedVacancyAndUnfinishedDraft()
    {
        var job = new Vacancy(Guid.NewGuid(), "Analista", 1);
        var contact = Contact();
        Assert.IsNotNull(contact.Check(null, job.Id, false));
        Assert.IsNotNull(contact.Check(Board(job, false), job.Id, false));
        Assert.IsNotNull(contact.Check(Board(job), Guid.NewGuid(), false));
        Assert.IsNotNull(contact.Check(Board(job), job.Id, true));
        job.Fill();
        Assert.IsNotNull(contact.Check(Board(job), job.Id, false));
    }

    [TestMethod]
    public void EmailMatchIsCaseInsensitiveAndScopedToTheSelectedVacancy()
    {
        var job = new Vacancy(Guid.NewGuid(), "Analista", 1);
        var other = new Vacancy(job.TenantId, "Diseño", 1);
        var recorded = new Candidacy(other, "Sol", "sol@example.test");
        Assert.IsNull(Contact().Check(Board(job, true, recorded), job.Id, false));
        Assert.IsNotNull(Contact().Check(Board(other, true, recorded), other.Id, false));
    }

    [TestMethod]
    [DataRow(" ", "sol@example.test")]
    [DataRow("=SUM(A1)", "sol@example.test")]
    [DataRow("Luz\nSol", "sol@example.test")]
    [DataRow("Luz\u202eSol", "sol@example.test")]
    [DataRow("Luz", "sin correo")]
    [DataRow("Luz", "sol@local")]
    [DataRow("Luz", "a@example.test,b@example.test")]
    [DataRow("Luz", "+sol@example.test")]
    public void InvalidContactIsRejectedWithoutEchoingPersonalData(string name, string email)
    {
        var job = new Vacancy(Guid.NewGuid(), "Analista", 1);
        var error = Contact(name, email).Check(Board(job), job.Id, false);
        Assert.IsNotNull(error);
        Assert.IsFalse(error.Contains(email, StringComparison.Ordinal));
    }

    [TestMethod]
    public void HonorsTheSameLengthLimitsAsTheApplicationForm()
    {
        var job = new Vacancy(Guid.NewGuid(), "Analista", 1);
        var name = new string('s', 120);
        var email = new string('x', 59) + "@" + new string('a', 60) + "." + new string('b', 60) + ".example.test.local";
        Assert.AreEqual(200, email.Length);
        Assert.IsNull(Contact(name, email).Check(Board(job), job.Id, false));
        Assert.IsNotNull(Contact(name + "s", email).Check(Board(job), job.Id, false));
        Assert.IsNotNull(Contact(name, email + "x").Check(Board(job), job.Id, false));
    }
}
