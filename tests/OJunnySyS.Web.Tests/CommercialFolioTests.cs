using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Web.Components.Shared;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class CommercialFolioTests
{
    private const string Order = "C-20261231125959-0123456789abcdef01234567ab123def";

    [TestMethod]
    public async Task Ending_is_a_search_hint_and_the_full_original_number_is_available()
    {
        var html = await RenderAsync(Order);
        StringAssert.Contains(html, "type=\"button\"");
        StringAssert.Contains(html, "sr-only");
        StringAssert.Contains(html, "ab123def");
        StringAssert.Contains(html, $">{Order}</strong>");
        Assert.IsFalse(IsOpen(html));
        Assert.IsTrue(IsOpen(await RenderAsync(Order, query: " AB123DEF ")));
        Assert.IsTrue(IsOpen(await RenderAsync(Order, query: "125959")));
        Assert.IsFalse(IsOpen(await RenderAsync(Order, query: "Proveedor del Norte")));
        StringAssert.Contains(CommercialFolio.ForOrderNotice(Order), "ab123def");
    }

    [TestMethod]
    public async Task Repeated_endings_reveal_both_distinct_originals()
    {
        const string second = "C-20261231125959-fedcba9876543210fedcba98ab123def";
        foreach (var number in new[] { Order, second })
        {
            var html = await RenderAsync(number, repeated: true);
            Assert.IsTrue(IsOpen(html));
            StringAssert.Contains(html, $">{number}</strong>");
        }
    }

    [TestMethod]
    public async Task Daily_quotes_preserve_all_characters_even_with_the_same_sequence()
    {
        foreach (var number in new[] { "COT-20261230-0007", "COT-20261231-0007" })
        {
            var html = await RenderAsync(number, purchase: false);
            StringAssert.Contains(html, ">0007</span>");
            Assert.AreEqual(number, Regex.Replace(html, "<[^>]+>", "").Trim());
        }
    }

    [TestMethod]
    public async Task Custom_numbers_and_invalid_generated_formats_are_shown_verbatim()
    {
        foreach (var number in new[] { "OC-27", "C-20261101-0001", "C-20260231125959-0123456789abcdef01234567ab123def" })
        {
            var html = await RenderAsync(number);
            Assert.IsFalse(html.Contains("<button", StringComparison.Ordinal));
            StringAssert.Contains(html, $">{number}</strong>");
            Assert.AreEqual(number, CommercialFolio.ForOrderNotice(number));
        }
    }

    private static bool IsOpen(string html) => html.Contains("aria-expanded=\"true\"", StringComparison.Ordinal);

    private static async Task<string> RenderAsync(string number, bool purchase = true, string query = "", bool repeated = false)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<CommercialFolio>(
                ParameterView.FromDictionary(new Dictionary<string, object?>
                {
                    [nameof(CommercialFolio.Number)] = number,
                    [nameof(CommercialFolio.Purchase)] = purchase,
                    [nameof(CommercialFolio.Query)] = query,
                    [nameof(CommercialFolio.SameEnding)] = repeated
                }));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }
}
