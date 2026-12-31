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
    public void Dashboard_keeps_compact_mobile_groups_and_separates_live_balances_from_period_sales()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OJunnySyS.slnx")))
            root = root.Parent;
        Assert.IsNotNull(root, "Test must run from a checkout of OJunnySyS.");

        var markup = File.ReadAllText(Path.Combine(root.FullName, "src", "OJunnySyS.Web", "Components", "Pages", "Home.razor"));
        // The period is a statement. Its six figures share one layout and the two activity counts stay side by side.
        Assert.AreEqual(6, markup.Split("<StatementFigure ", StringSplitOptions.None).Length - 1);
        StringAssert.Contains(markup, "grid min-w-0 grid-cols-2 gap-3");
        StringAssert.Contains(markup, "Saldos pendientes");
        StringAssert.Contains(markup, "DashboardReportLinks.SalesPeriod(_salesReport!.From, _salesReport.To)");
        Assert.IsTrue(markup.Contains("grid grid-cols-2 gap-2.5 sm:gap-3 xl:grid-cols-4", StringComparison.Ordinal));
        Assert.IsTrue(markup.Contains("data-dashboard-widget", StringComparison.Ordinal), "Dashboard cards must remain inside the user-organizable groups.");

        var reports = File.ReadAllText(Path.Combine(root.FullName, "src", "OJunnySyS.Web", "Components", "Pages", "Reports.razor"));
        Assert.AreEqual(2, reports.Split("grid grid-cols-2 gap-2.5 sm:gap-3 xl:grid-cols-4", StringSplitOptions.None).Length - 1,
            "Sales and cash KPIs must both remain compact in a narrow viewport.");
    }

    [TestMethod]
    public async Task Statement_figure_preserves_amount_and_exposes_caption_without_raw_markup()
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var markup = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var figure = await renderer.RenderComponentAsync<StatementFigure>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(StatementFigure.Label)] = "DEVOLUCIONES",
                [nameof(StatementFigure.Value)] = "RD$1,092.05",
                [nameof(StatementFigure.Note)] = "A < B"
            }));
            return figure.ToHtmlString();
        });
        StringAssert.Contains(markup, "<dt ");
        StringAssert.Contains(markup, "<dd ");
        StringAssert.Contains(markup, "DEVOLUCIONES");
        StringAssert.Contains(markup, "RD$1,092.05");
        StringAssert.Contains(markup, "A &lt; B");
    }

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
