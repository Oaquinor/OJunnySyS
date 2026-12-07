using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Infrastructure.Fiscal;
using OJunnySyS.Web.Components.Shared;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class ReportQrCodeRenderingTests
{
    [TestMethod]
    public async Task Report_qr_embeds_a_generated_svg_and_encodes_its_caption()
    {
        var markup = await RenderAsync("https://example.test/venta/001?nota=<script>alert(1)</script>");
        var source = System.Text.RegularExpressions.Regex.Match(markup, "src=\"([^\"]+)\"").Groups[1].Value;
        source = System.Net.WebUtility.HtmlDecode(source);
        Assert.IsTrue(source.StartsWith("data:image/svg+xml;base64,", StringComparison.Ordinal));
        var svg = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(source.Split(',', 2)[1]));
        StringAssert.Contains(svg, "<svg");
        StringAssert.Contains(svg, "<path");
        StringAssert.Contains(markup, "&lt;script&gt;");
        Assert.IsFalse(markup.Contains("<script>", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task Unresolved_fields_and_oversized_content_do_not_emit_a_misleading_qr()
    {
        foreach (var content in new[] { "", "{{venta.numero}}", new string('ñ', 751) })
        {
            var markup = await RenderAsync(content);
            Assert.IsFalse(markup.Contains("<img", StringComparison.Ordinal));
        }
    }

    private static async Task<string> RenderAsync(string content)
    {
        using var services = new ServiceCollection().AddLogging()
            .AddSingleton<IQrCodeRenderer, PaymentQrCodeRenderer>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var result = await renderer.RenderComponentAsync<ReportQrCode>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { [nameof(ReportQrCode.Payload)] = content }));
            return result.ToHtmlString();
        });
    }
}
