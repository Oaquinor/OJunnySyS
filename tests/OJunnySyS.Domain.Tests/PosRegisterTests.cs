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
}
