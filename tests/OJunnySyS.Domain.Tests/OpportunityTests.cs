using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Crm;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class OpportunityTests
{
    [TestMethod]
    public void UpdateDetails_ChangesCommercialInformationAndAssignee()
    {
        var tenantId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var firstAssignee = Guid.NewGuid();
        var nextAssignee = Guid.NewGuid();
        var opportunity = new Opportunity(tenantId, customerId, "Renovación", 1200m,
            new DateOnly(2027, 1, 15), "Propuesta inicial", firstAssignee);

        opportunity.UpdateDetails("Renovación anual", 2400.50m, new DateOnly(2027, 2, 1), "  En negociación  ", nextAssignee);

        Assert.AreEqual("Renovación anual", opportunity.Title);
        Assert.AreEqual(2400.50m, opportunity.ExpectedValue);
        Assert.IsTrue(opportunity.ExpectedCloseDate.HasValue);
        Assert.AreEqual(new DateOnly(2027, 2, 1), opportunity.ExpectedCloseDate.Value);
        Assert.AreEqual("En negociación", opportunity.Description);
        Assert.AreEqual(nextAssignee, opportunity.AssignedToUserId);
        Assert.AreEqual(OpportunityStage.Qualification, opportunity.Stage);
    }

    [TestMethod]
    public void UpdateDetails_RejectsClosedOpportunities()
    {
        var opportunity = new Opportunity(Guid.NewGuid(), Guid.NewGuid(), "Venta consultiva", 500m, null, null);
        opportunity.MoveTo(OpportunityStage.Won, DateTimeOffset.UtcNow);

        Assert.ThrowsExactly<DomainException>(() => opportunity.UpdateDetails("Cambiar después del cierre", 800m, null, null, null));
        Assert.AreEqual("Venta consultiva", opportunity.Title);
        Assert.AreEqual(OpportunityStage.Won, opportunity.Stage);
    }
}
