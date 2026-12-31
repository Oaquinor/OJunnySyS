using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.UI.Components.Shared;
using OJunnySyS.Web.Components.Shared;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class SalesProductPhotoTests
{
    private const string Asset = "/media/products/0123456789abcdef0123456789abcdef";

    [TestMethod]
    public async Task Selected_product_renders_a_named_preview_button_without_submitting_the_form()
    {
        foreach (var path in new[] { Asset + ".png", Asset + ".webp", Asset + ".jpg" })
        {
            var markup = WebUtility.HtmlDecode(await RenderAsync(path));
            StringAssert.Contains(markup, "aria-label=\"Ampliar foto de Café · CAF-001\"");
            StringAssert.Contains(markup, "type=\"button\"");
            StringAssert.Contains(markup, "aria-haspopup=\"dialog\"");
            StringAssert.Contains(markup, $"src=\"{path}\"");
            StringAssert.Contains(markup, "referrerpolicy=\"no-referrer\"");
            StringAssert.Contains(markup, "loading=\"eager\"");
            StringAssert.Contains(markup, "object-contain");
            Assert.IsFalse(markup.Contains("role=\"dialog\"", StringComparison.Ordinal));
        }
    }

    [TestMethod]
    public async Task Added_line_loads_https_photo_lazily_and_keeps_query_values_encoded()
    {
        const string path = "https://catalog.example.test/p.png?size=800&v=2";
        var markup = await RenderAsync(path, compact: true);
        StringAssert.Contains(markup, "loading=\"lazy\"");
        StringAssert.Contains(markup, "referrerpolicy=\"no-referrer\"");
        StringAssert.Contains(markup, "src=\"https://catalog.example.test/p.png?size=800&amp;v=2\"");
    }

    [TestMethod]
    public async Task Missing_or_unsafe_photo_has_no_image_button_placeholder_or_network_target()
    {
        foreach (var path in new string?[] { null, "", " ", "/media/products/../private.jpg", Asset + ".svg",
            Asset + ".jpg?download=true", Asset + ".png\n", "data:image/svg+xml,invalid", "javascript:void(0)",
            "http://catalog.example.test/p.png", "//external.example.test/image.png", "https://user:secret@example.test/p.png" })
        {
            Assert.IsFalse(ProductPhotoSource.IsAllowed(path));
            Assert.AreEqual(string.Empty, (await RenderAsync(path)).Trim());
        }
    }

    private static async Task<string> RenderAsync(string? url, bool compact = false)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<SalesProductPhoto>(
                ParameterView.FromDictionary(new Dictionary<string, object?>
                {
                    [nameof(SalesProductPhoto.ImageUrl)] = url,
                    [nameof(SalesProductPhoto.Name)] = "Café",
                    [nameof(SalesProductPhoto.Sku)] = "CAF-001",
                    [nameof(SalesProductPhoto.Compact)] = compact
                }));
            return root.ToHtmlString();
        });
    }
}
