using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Web.Components.Shared;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class MetricCardIconTests
{
    [TestMethod]
    public async Task Metric_card_renders_shared_svg_icon_instead_of_text_glyph()
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var markup = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<MetricCard>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(MetricCard.Label)] = "STOCK POR REPONER",
                [nameof(MetricCard.Value)] = "3",
                [nameof(MetricCard.Icon)] = "warning"
            }));
            return root.ToHtmlString();
        });

        StringAssert.Contains(markup, "<svg");
        StringAssert.Contains(markup, "M12 9v4m0 4h.01");
        Assert.IsFalse(markup.Contains(">warning</", StringComparison.Ordinal));
    }
}
