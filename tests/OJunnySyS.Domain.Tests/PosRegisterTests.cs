using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Pos;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class PosRegisterTests
{
    [TestMethod]
    public void DefaultSeller_UsesOptimisticRevisionAndCanBeCleared()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        var sellerId = Guid.NewGuid();

        register.SetDefaultSeller(sellerId, register.Revision);

        Assert.AreEqual(sellerId, register.DefaultSellerUserId);
        Assert.AreEqual(1, register.Revision);
        Assert.Throws<ConcurrencyConflictException>(() => register.SetDefaultSeller(Guid.NewGuid(), 0));

        register.SetDefaultSeller(null, register.Revision);
        Assert.IsNull(register.DefaultSellerUserId);
        Assert.AreEqual(2, register.Revision);
    }

    [TestMethod]
    public void AuthorizedUsers_EmptyMeansEveryoneAndChangesUseOptimisticRevision()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        register.SetAuthorizedUsers([second, first], register.Revision);

        CollectionAssert.AreEquivalent(new[] { first, second }, register.AuthorizedUsers.Select(x => x.UserId).ToArray());
        Assert.AreEqual(1, register.Revision);
        Assert.Throws<ConcurrencyConflictException>(() => register.SetAuthorizedUsers([], 0));

        register.SetAuthorizedUsers([], register.Revision);
        Assert.AreEqual(0, register.AuthorizedUsers.Count);
        Assert.AreEqual(2, register.Revision);
    }

    [TestMethod]
    public void AuthorizedUsers_RejectsEmptyAndDuplicateIds()
    {
        var register = new PosRegister(Guid.NewGuid(), "MAIN", "Caja principal", Guid.NewGuid());
        var userId = Guid.NewGuid();

        Assert.Throws<DomainException>(() => register.SetAuthorizedUsers([Guid.Empty], register.Revision));
        Assert.Throws<DomainException>(() => register.SetAuthorizedUsers([userId, userId], register.Revision));
        Assert.AreEqual(0, register.Revision);
    }
}
