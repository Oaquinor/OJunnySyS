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
        Assert.IsTrue(markup.Contains("fixed inset-x-0 bottom-0 z-30", StringComparison.Ordinal), "Narrow POS must keep checkout controls visible over the catalog.");
        Assert.IsTrue(markup.Contains("max-h-[70dvh]", StringComparison.Ordinal), "Order panel must stay within a viewport-relative height.");
        Assert.IsTrue(markup.Contains("lg:static", StringComparison.Ordinal), "Desktop order panel must remain in the two-column layout.");
        Assert.IsTrue(markup.Contains("grid-cols-[auto_minmax(0,1fr)_auto]", StringComparison.Ordinal), "Product cards must use a compact three-part layout.");
        var photo = File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!, "PosProductPhoto.razor"));
        Assert.IsTrue(markup.Contains("<PosProductPhoto Product=\"product\" />", StringComparison.Ordinal));
        Assert.IsTrue(photo.Contains("<ProductCategoryIcon Category=\"@Product.Category\" />", StringComparison.Ordinal), "Products without a photo must use a category-specific shared SVG icon.");
        Assert.IsTrue(markup.Contains("aria-label=\"Resumen de la venta\"", StringComparison.Ordinal) && markup.Contains("Ver venta</button>", StringComparison.Ordinal), "Mobile must keep a compact order summary and an explicit open action available.");
        Assert.IsTrue(photo.Contains("src=\"@url\" alt=\"\"", StringComparison.Ordinal) && photo.Contains("ProductPhotoSource.IsAllowed(Product.ImageUrl)", StringComparison.Ordinal) && markup.Contains("@product.Name", StringComparison.Ordinal), "The POS must render a product photo when one is configured.");
        Assert.IsTrue(markup.Contains("<AppIcon Name=\"add\" CssClass=\"size-4\"", StringComparison.Ordinal), "Product cards must show an SVG add affordance.");
        Assert.IsTrue(markup.Contains("<AppIcon Name=\"minus\" CssClass=\"size-4\"", StringComparison.Ordinal), "Cart quantity controls must use the shared SVG icon set.");
        Assert.IsTrue(markup.Contains("aria-label=\"Artículos y opciones de la venta\" tabindex=\"0\"", StringComparison.Ordinal), "Order details must be keyboard focusable.");

        var cssPath = Path.Combine(root.FullName, "src", "OJunnySyS.Web", "wwwroot", "tailwind.css");
        var css = File.ReadAllText(cssPath);
        Assert.IsTrue(css.Contains("max-height:70dvh", StringComparison.Ordinal), "Tailwind must emit the narrow checkout height utility.");

        var scrollRegion = markup.IndexOf("aria-label=\"Artículos y opciones de la venta\"", StringComparison.Ordinal);
        var checkout = scrollRegion < 0 ? -1 : markup.IndexOf("id=\"pos-checkout\"", scrollRegion, StringComparison.Ordinal);
        Assert.IsTrue(scrollRegion >= 0 && checkout > scrollRegion, "Checkout action must follow the scrollable cart region in the order grid.");
    }
}
