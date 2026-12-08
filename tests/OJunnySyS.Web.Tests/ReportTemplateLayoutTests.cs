using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Infrastructure.Fiscal;
using OJunnySyS.Web.Components.Pages;
using OJunnySyS.Web.Components.Shared;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class ReportTemplateLayoutTests
{
    [TestMethod]
    public async Task Purchase_fields_are_encoded_and_detail_remains_when_the_template_omits_a_table()
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var definition = new ReportDesignDocument { Elements = [new() { Text = "{{compra.numero}} · {{compra.proveedor}}", GridRow = 1 }] };
        var result = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<ReportTemplateLayout>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(ReportTemplateLayout.Definition)] = definition,
                [nameof(ReportTemplateLayout.Fields)] = new Dictionary<string, string> { ["compra.numero"] = "OC-001", ["compra.proveedor"] = "Proveedor <script>" },
                [nameof(ReportTemplateLayout.Detail)] = (RenderFragment)(builder => builder.AddContent(0, "Detalle obligatorio"))
            }));
            return root.ToHtmlString();
        });
        StringAssert.Contains(result, "OC-001");
        StringAssert.Contains(result, "&lt;script&gt;");
        StringAssert.Contains(result, "Detalle obligatorio");
        Assert.IsFalse(result.Contains("<script>", StringComparison.Ordinal));
    }
}
