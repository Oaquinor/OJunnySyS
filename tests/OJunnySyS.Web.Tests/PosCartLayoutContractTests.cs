namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class PosCartLayoutContractTests
{
    [TestMethod]
    public void PosMarkup_KeepsCatalogAndOrderScrollableWithCheckoutOutsideCartScroll()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OJunnySyS.slnx")))
            root = root.Parent;
        Assert.IsNotNull(root, "Test must run from a checkout of OJunnySyS.");

        var path = Path.Combine(root.FullName, "src", "OJunnySyS.PosClient", "Pages", "PosClientPage.razor");
        var markup = File.ReadAllText(path);

        Assert.IsTrue(markup.Contains("lg:overflow-hidden", StringComparison.Ordinal), "Desktop POS must constrain page overflow.");
        Assert.IsTrue(markup.Contains("lg:min-h-0 lg:overflow-y-auto", StringComparison.Ordinal), "Catalog must own its desktop scroll area.");
        Assert.IsTrue(markup.Contains("sticky bottom-0 z-10", StringComparison.Ordinal), "Narrow POS must keep the order panel anchored while browsing.");
        Assert.IsTrue(markup.Contains("max-h-[min(70dvh,38rem)]", StringComparison.Ordinal), "Order panel must stay within a viewport-relative height.");
        Assert.IsTrue(markup.Contains("aria-label=\"Artículos y opciones de la venta\" tabindex=\"0\"", StringComparison.Ordinal), "Order details must be keyboard focusable.");

        var scrollRegion = markup.IndexOf("aria-label=\"Artículos y opciones de la venta\"", StringComparison.Ordinal);
        var checkout = scrollRegion < 0 ? -1 : markup.IndexOf("id=\"pos-checkout\"", scrollRegion, StringComparison.Ordinal);
        Assert.IsTrue(scrollRegion >= 0 && checkout > scrollRegion, "Checkout action must follow the scrollable cart region in the order grid.");
    }
}
