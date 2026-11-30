using Microsoft.VisualStudio.TestTools.UnitTesting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Reporting;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class ReportFavoriteTests
{
    [TestMethod]
    public void Favorite_requires_an_owner_and_a_supported_report_key()
    {
        var tenantId = Guid.NewGuid();
        Assert.Throws<DomainException>(() => new ReportFavorite(tenantId, Guid.Empty, ReportFavoriteKeys.Sales));
        Assert.Throws<DomainException>(() => new ReportFavorite(tenantId, Guid.NewGuid(), "https://untrusted.example"));

        var favorite = new ReportFavorite(tenantId, Guid.NewGuid(), ReportFavoriteKeys.CashFlow);
        Assert.AreEqual(tenantId, favorite.TenantId);
        Assert.AreEqual(ReportFavoriteKeys.CashFlow, favorite.ReportKey);
    }
}
