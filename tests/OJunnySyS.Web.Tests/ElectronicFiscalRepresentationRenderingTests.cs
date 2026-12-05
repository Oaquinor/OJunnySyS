using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Web.Components.Shared;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class ElectronicFiscalRepresentationRenderingTests
{
    [TestMethod]
    public async Task Rendered_representation_marks_each_page_and_repeats_the_fiscal_timbre()
    {
        var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var document = CreateLongDocument();
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(ElectronicFiscalRepresentation.Document)] = document,
            [nameof(ElectronicFiscalRepresentation.DocumentNumber)] = "E310000000001",
            [nameof(ElectronicFiscalRepresentation.ElementId)] = "fiscal-ri-preview"
        });

        var markup = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<ElectronicFiscalRepresentation>(parameters)).ToHtmlString());

        if (Environment.GetEnvironmentVariable("OJUNNYSYS_FISCAL_RI_RENDER_PATH") is { Length: > 0 } outputPath)
        {
            var fullPath = Path.GetFullPath(outputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            await File.WriteAllTextAsync(fullPath, markup, Encoding.UTF8);
        }

        Assert.AreEqual(3, Count(markup, "class=\"fiscal-ri-page"));
        StringAssert.Contains(markup, "table-fixed", "The rendered print layout must use constrained table sizing.");
        Assert.AreEqual(3, Count(markup, "<img class=\"size-24 object-contain print:size-28\""));
        StringAssert.Contains(markup, "Página</dt><dd class=\"m-0 text-right font-semibold\">1 de 3");
        StringAssert.Contains(markup, "Subtotal gravado página");
        StringAssert.Contains(markup, "Subtotal ITBIS página");
        Assert.AreEqual(1, Count(markup, "1,416.00"), "Only the last page carries the full document total.");
    }

    private static ElectronicFiscalRepresentationDto CreateLongDocument()
    {
        var lines = Enumerable.Range(1, 12)
            .Select(number => new ElectronicFiscalRepresentationLineDto(number,
                $"Producto fiscal de prueba {number:00} con una descripción extensa para medir el alto de la línea impresa",
                "UND", 1m, 118m, 0m, 18m, 100m, false, 1))
            .ToArray();
        return new("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'%3E%3Crect width='100' height='100' fill='white'/%3E%3Cpath fill='black' d='M0 0h30v30H0zM70 0h30v30H70zM0 70h30v30H0zM35 5h10v10H35zM55 5h10v10H55zM35 25h10v10H35zM20 40h60v20H20zM30 80h10v10H30zM60 80h10v10H60z'/%3E%3C/svg%3E", "https://ecf.dgii.gov.do/ecf/ConsultaTimbre?ENCF=E310000000001",
            "ABC123", "05-12-2026 12:00:00", new DateOnly(2026, 12, 5), null,
            "Factura de Crédito Fiscal Electrónica", "Comercio de Prueba SRL", "101010101", "Av. Principal 123",
            "010100", "Santo Domingo", "010000", "Distrito Nacional", "Cliente Ejemplo SRL", "131880681",
            "Calle Cliente 42", new DateOnly(2027, 12, 31), 1200m, 0m, 216m, 1416m, lines, null);
    }

    private static int Count(string value, string fragment)
    {
        var count = 0;
        var offset = 0;
        while ((offset = value.IndexOf(fragment, offset, StringComparison.Ordinal)) >= 0)
        {
            count++;
            offset += fragment.Length;
        }
        return count;
    }
}
