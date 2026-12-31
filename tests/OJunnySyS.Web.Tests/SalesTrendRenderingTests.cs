using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Web.Components.Pages;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class SalesTrendRenderingTests
{
    private static readonly DateOnly From = new(2026, 12, 1);
    private static readonly DateOnly To = new(2026, 12, 31);

    // Solo las líneas del gráfico representan días adyacentes. Los controles SVG
    // del detalle también tienen remates redondos, pero no describen ventas.
    internal static int ConnectedDays(string markup)
        => System.Text.RegularExpressions.Regex.Matches(markup, @"<line\b[^>]*\bstroke-linecap=""round""").Count;

    [TestMethod]
    public async Task Chart_preserves_dates_negative_values_and_accessible_detail()
    {
        var markup = await RenderAsync([new(To, -50m), new(From, 100m), new(From.AddDays(15), 0m)]);
        StringAssert.Contains(markup, "cx=\"10\" cy=\"20\"");
        StringAssert.Contains(markup, "cx=\"310\" cy=\"140\"");
        StringAssert.Contains(markup, "cx=\"610\" cy=\"200\"");
        Assert.IsFalse(ConnectedDays(markup) > 0, "Fechas sin movimientos no deben conectarse ni interpolarse.");
        StringAssert.Contains(markup, "y1=\"140\"");
        StringAssert.Contains(markup, "fill=\"#ba5047\"");
        StringAssert.Contains(markup, "Ver importes por d");
        StringAssert.Contains(markup, "<table");
        Assert.AreEqual(4, markup.Split("<tr>", StringSplitOptions.None).Length - 1);
    }

    [TestMethod]
    public async Task Chart_with_no_data_or_only_zero_has_no_imaginary_sales()
    {
        var empty = await RenderAsync([]);
        StringAssert.Contains(empty, "Sin movimientos");
        Assert.IsFalse(empty.Contains("<circle", StringComparison.Ordinal));
        var zero = await RenderAsync([new(From, 0m)]);
        StringAssert.Contains(zero, "cy=\"110\"");
        Assert.IsFalse(ConnectedDays(zero) > 0);
    }

    private static async Task<string> RenderAsync(IReadOnlyList<DailySalesSummary> rows)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var component = await renderer.RenderComponentAsync<SalesTrend>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(SalesTrend.Items)] = rows,
                [nameof(SalesTrend.From)] = From,
                [nameof(SalesTrend.To)] = To,
                [nameof(SalesTrend.Currency)] = "DOP"
            }));
            return component.ToHtmlString();
        });
    }
}
