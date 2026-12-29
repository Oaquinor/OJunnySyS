using OJunnySyS.Web.Navigation;
namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class RecruitmentPrintNavigationTests
{
    [TestMethod]
    public void VacancyPrintStaysWithinTheRecruitmentNavigationModule()
    {
        var recruitment = ModuleNavigationCatalog.GetModuleForPath("/app/hr/recruitment");
        var print = ModuleNavigationCatalog.GetModuleForPath("/app/hr/recruitment/vacancies/" + Guid.NewGuid() + "/print");
        Assert.IsNotNull(recruitment);
        Assert.IsNotNull(print);
        Assert.AreEqual(recruitment.Key, print.Key);
    }
}
