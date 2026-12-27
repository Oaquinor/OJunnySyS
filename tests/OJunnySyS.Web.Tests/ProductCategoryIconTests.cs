using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.UI.Components.Shared;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class ProductCategoryIconTests
{
    [TestMethod]
    public async Task Category_fallbacks_render_distinct_shared_svg_icons()
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        async Task<string> Render(string category) => await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<ProductCategoryIcon>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(ProductCategoryIcon.Category)] = category
            }));
            return root.ToHtmlString();
        });

        var coffee = await Render("Café / Grano");
        var drinks = await Render("Bebidas");
        var gifts = await Render("Regalos");
        var accessories = await Render("Accesorios");

        foreach (var markup in new[] { coffee, drinks, gifts, accessories })
            StringAssert.Contains(markup, "<svg");
        Assert.AreNotEqual(coffee, drinks);
        Assert.AreNotEqual(drinks, gifts);
        Assert.AreNotEqual(gifts, accessories);
    }
}
