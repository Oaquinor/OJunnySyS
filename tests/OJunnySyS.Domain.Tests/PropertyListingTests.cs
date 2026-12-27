using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.RealEstate;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class PropertyListingTests
{
    [TestMethod]
    public void OnePendingVisitPreventsRetiringAndRetainsTheOriginalContact()
    {
        var property = new PropertyListing(Guid.NewGuid(), "qa-001", "Apartamento QA", "Zona QA", ListingIntent.Rent, 18000.25m);
        var now = new DateTime(2026, 12, 21, 9, 0, 0);
        var date = DateOnly.FromDateTime(now);
        var customer = Guid.NewGuid();
        property.ScheduleVisit(customer, date, new TimeOnly(9, 30), now);
        Assert.AreEqual("QA-001", property.Code);
        Assert.AreEqual(customer, property.VisitCustomerId);
        Assert.AreEqual(570, property.VisitMinute);
        Assert.AreEqual(1L, property.Revision);
        Assert.ThrowsExactly<DomainException>(() => property.ScheduleVisit(Guid.NewGuid(), date, new TimeOnly(10, 0), now));
        Assert.ThrowsExactly<DomainException>(() => property.SetAvailability(false));
        property.ClearVisit();
        property.SetAvailability(false);
        Assert.IsFalse(property.IsAvailable);
        Assert.IsNull(property.VisitTime);
        Assert.AreEqual(3L, property.Revision);
    }

    [TestMethod]
    public void RejectsPastVisitsAndSubCentAskingPrice()
    {
        var now = new DateTime(2026, 12, 21, 9, 0, 0);
        Assert.ThrowsExactly<DomainException>(() => new PropertyListing(Guid.NewGuid(), "QA", "Casa", "Zona", ListingIntent.Sale, 50.001m));
        var property = new PropertyListing(Guid.NewGuid(), "QA", "Casa", "Zona", ListingIntent.Sale, 50m);
        Assert.ThrowsExactly<DomainException>(() => property.ScheduleVisit(Guid.NewGuid(), DateOnly.FromDateTime(now), new TimeOnly(8, 0), now));
        Assert.IsNull(property.VisitCustomerId);
    }
}
