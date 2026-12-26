using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class DisplayFormatTests
{
    [TestMethod]
    public void Quantity_RemovesStorageScaleButKeepsFourFractionalDigits()
    {
        Assert.AreEqual("2", DisplayFormat.Quantity(2.0000m));
        Assert.AreEqual("1.2345", DisplayFormat.Quantity(1.2345m));
        Assert.AreEqual("0.0001", DisplayFormat.Quantity(0.0001m));
    }
}
