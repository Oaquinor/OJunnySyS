using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Web.Components.Pages;
using OJunnySyS.Web.Components.Shared;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class ReportTemplateReceiptPrivacyTests
{
    private const string Customer = "CLIENTE-PRUEBA-719";

    [TestMethod]
    public async Task Hidden_or_unknown_customer_preference_excludes_personal_fields_and_dependent_codes()
    {
        foreach (var preference in new bool?[] { false, null })
        {
            var (html, codes) = await RenderAsync(preference);
            Assert.IsFalse(html.Contains(Customer, StringComparison.Ordinal));
            Assert.IsFalse(html.Contains("{{venta.cliente}}", StringComparison.OrdinalIgnoreCase));
            StringAssert.Contains(html, "Ref. V-42");
            CollectionAssert.AreEquivalent(new[] { "QR-V-42", "BC-V-42" }, codes);
        }
    }

    [TestMethod]
    public async Task Enabled_customer_preference_includes_text_signature_and_codes()
    {
        var (html, codes) = await RenderAsync(true);
        StringAssert.Contains(html, $"<strong>{Customer}</strong>");
        StringAssert.Contains(html, $"Ref. V-42 {Customer}");
        StringAssert.Contains(html, $"Firma {Customer}");
        CollectionAssert.AreEquivalent(new[] { "QR-V-42", "BC-V-42", $"QR-{Customer}", $"BC-{Customer}" }, codes);
    }

    [TestMethod]
    public async Task BranchCanRedactMoreAndNeverReenablePersonalDataHiddenByCompany()
    {
        var layout = new PosReceiptLayoutDto(ShowCustomer: false, ShowSku: false, ShowTax: false,
            ShowUnitPrice: false, ShowLineTotals: false);
        var (html, codes) = await RenderAsync(true, layout);
        StringAssert.Contains(html, "Producto test");
        foreach (var hidden in new[] { Customer, "SKU-PRIVADO", "Impuestos", ">PRECIO<", ">IMPORTE<" })
            Assert.IsFalse(html.Contains(hidden, StringComparison.Ordinal));
        CollectionAssert.AreEquivalent(new[] { "QR-V-42", "BC-V-42" }, codes);
        var disabled = await RenderAsync(false, layout with { ShowCustomer = true });
        Assert.IsFalse(disabled.Html.Contains(Customer, StringComparison.Ordinal));
    }

    private static async Task<(string Html, List<string> Codes)> RenderAsync(bool? showCustomer, PosReceiptLayoutDto? layout = null)
    {
        var probe = new CodeProbe();
        using var services = new ServiceCollection().AddLogging()
            .AddSingleton<IBusinessClock>(new TestClock())
            .AddSingleton<IQrCodeRenderer>(probe).AddSingleton<IBarcodeRenderer>(probe)
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var definition = new ReportDesignDocument
        {
            Elements =
            [
                new() { Text = "Ref. {{venta.numero}} {{Venta.Cliente}}" },
                new() { Type = "signature", Text = "Firma {{venta.cliente}}" },
                new() { Type = "qr", Text = "QR-{{VENTA.CLIENTE}}" },
                new() { Type = "barcode", Text = "BC-{{venta.cliente}}" },
                new() { Type = "qr", Text = "QR-{{venta.numero}}" },
                new() { Type = "barcode", Text = "BC-{{venta.numero}}" }
            ]
        };
        var receipt = new SaleReceiptDto(Guid.NewGuid(), "V-42", Customer, 1, 0, 0, 1,
            PaymentMethod.Cash, SaleStatus.Completed, DateTimeOffset.UnixEpoch, "POS",
            [new(Guid.NewGuid(), "SKU-PRIVADO", "Producto test", 1, 1, 1)],
            BranchPrintDetails: new(null, null, null, null, null, null, layout));
        var settings = showCustomer.HasValue
            ? new TenantBusinessSettingsDto("Demo", "demo", "UTC", "DOP", 0, "Demo", "", "", "", "", "", "", "",
                80, showCustomer.Value, true, true, "classic", false, "classic", 12, 0, 0, true, true)
            : null;
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<ReportTemplateReceipt>(
                ParameterView.FromDictionary(new Dictionary<string, object?>
                {
                    [nameof(ReportTemplateReceipt.Definition)] = definition,
                    [nameof(ReportTemplateReceipt.Receipt)] = receipt,
                    [nameof(ReportTemplateReceipt.TemplateName)] = "Demo",
                    [nameof(ReportTemplateReceipt.Settings)] = settings
                }));
            return root.ToHtmlString();
        });
        return (html, probe.Codes);
    }

    private sealed class CodeProbe : IQrCodeRenderer, IBarcodeRenderer
    {
        public List<string> Codes { get; } = [];

        public string RenderSvg(string value)
        {
            Codes.Add(value);
            return "<svg/>";
        }
    }

    private sealed class TestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UnixEpoch;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instantUtc) => instantUtc;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => throw new NotSupportedException();
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly startInclusive, DateOnly endInclusive) =>
            throw new NotSupportedException();
    }
}
