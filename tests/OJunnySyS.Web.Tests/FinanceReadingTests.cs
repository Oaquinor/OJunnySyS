using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Web.Components.Shared;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class FinanceReadingTests
{
    [TestMethod]
    public void Financial_jump_links_move_focus_without_discarding_an_applied_period()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OJunnySyS.slnx")))
            root = root.Parent;
        Assert.IsNotNull(root);
        var source = File.ReadAllText(Path.Combine(root.FullName, "src", "OJunnySyS.Web",
            "Components", "Pages", "FinancialReports.razor"));
        foreach (var section in new[] { "resultados", "situacion" })
        {
            var line = source.Split('\n').Single(item => item.Contains($"href=\"@Navigation.SectionHref(\"{section}\")\"", StringComparison.Ordinal));
            StringAssert.Contains(line, "@onclick:preventDefault");
            StringAssert.Contains(line, "FocusAsync()");
            StringAssert.Contains(source, $"id=\"{section}\" tabindex=\"-1\"");
        }
        Assert.AreEqual(1, source.Split("href=\"/app/accounting#balance\"", StringSplitOptions.None).Length - 1);
        Assert.IsFalse(source.Contains("target=\"_top\"", StringComparison.Ordinal));
        StringAssert.Contains(source, "from={_appliedFrom:yyyy-MM-dd}&to={_appliedTo:yyyy-MM-dd}");
    }

    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation(string uri) => Initialize("https://example.test/", uri);
    }

    [TestMethod]
    public void SectionHref_preserves_path_and_query_and_replaces_the_previous_anchor()
    {
        const string url = "https://example.test/app/reports/financial-statements?from=2026-02-01&to=2026-02-28";
        var nav = new TestNavigation(url + "#resultados");
        Assert.AreEqual(url + "#situacion", nav.SectionHref("situacion"));
        Assert.AreEqual(url + "#resultados", nav.Uri);
    }

    [TestMethod]
    public async Task Statement_preserves_signed_percentages_and_does_not_clip_oversized_shares()
    {
        var html = await RenderStatementAsync(100, -25, 125, 12.5m);
        StringAssert.Contains(html, $"{-25m:0.0} %");
        StringAssert.Contains(html, $"{125m:0.0} %");
        StringAssert.Contains(html, "width:12.5%");
        Assert.AreEqual(1, html.Split("style=\"width:", StringSplitOptions.None).Length - 1);
        StringAssert.Contains(html, "tabindex=\"0\"");
        StringAssert.Contains(html, "scope=\"row\"");
        StringAssert.Contains(html, "USD");
    }

    [TestMethod]
    public async Task Statement_distinguishes_missing_denominator_from_no_movements()
    {
        var zeroBase = await RenderStatementAsync(0, 20);
        StringAssert.Contains(zeroBase, "Sin base");
        Assert.IsFalse(zeroBase.Contains("style=\"width:", StringComparison.Ordinal));
        var empty = await RenderStatementAsync(0);
        StringAssert.Contains(empty, "Sin saldos contabilizados");
        Assert.IsFalse(empty.Contains("<table", StringComparison.Ordinal));
    }

    private static async Task<string> RenderStatementAsync(decimal denominator, params decimal[] amounts)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var lines = amounts.Select((amount, index) => new FinancialStatementLineDto(
            index.ToString(CultureInfo.InvariantCulture), "Demo", AccountType.Revenue, amount)).ToArray();
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var view = await renderer.RenderComponentAsync<StatementTable>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(StatementTable.Title)] = "Ingresos",
                    [nameof(StatementTable.Lines)] = lines,
                    [nameof(StatementTable.BaseAmount)] = denominator,
                    [nameof(StatementTable.Total)] = amounts.Sum(),
                    [nameof(StatementTable.CurrencyCode)] = "USD"
                }));
            return WebUtility.HtmlDecode(view.ToHtmlString());
        });
    }
}
