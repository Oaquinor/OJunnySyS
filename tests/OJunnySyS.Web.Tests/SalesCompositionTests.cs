using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Web.Components.Pages;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class SalesCompositionTests
{
    [TestMethod]
    public async Task Only_show_shares_for_two_to_five_positive_contributors()
    {
        foreach (var amounts in new decimal[][] { [10m], [1m, -1m], [10m, 0m], [1m, 2m, 3m, 4m, 5m, 6m] })
        {
            var html = await RenderAsync(amounts);
            Assert.IsFalse(html.Contains("conic-gradient", StringComparison.Ordinal));
            StringAssert.Contains(html, "Detalle");
        }
        StringAssert.Contains(await RenderAsync([10m, 15m]), "conic-gradient");
    }

    private static async Task<string> RenderAsync(decimal[] amounts)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var component = await renderer.RenderComponentAsync<ReportDistribution>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(ReportDistribution.Heading)] = "Medios",
                [nameof(ReportDistribution.Subtitle)] = "Cobros",
                [nameof(ReportDistribution.Items)] = amounts.Select(x => new ReportDistribution.Row("Medio", x, x.ToString())).ToArray(),
                [nameof(ReportDistribution.ShowComposition)] = true
            }));
            return component.ToHtmlString();
        });
    }
}
