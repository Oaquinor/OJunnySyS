using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.UI.Components.Shared;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class SharedActionRenderingTests
{
    private static async Task<string> Render<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var result = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return result.ToHtmlString();
        });
    }

    [TestMethod]
    public async Task Standalone_icon_is_named_while_decorative_icon_is_silent()
    {
        var args = new Dictionary<string, object?> { [nameof(AppIcon.Name)] = "phone" };
        var decorative = await Render<AppIcon>(args);
        StringAssert.Contains(decorative, "aria-hidden=\"true\"");
        StringAssert.Contains(decorative, "focusable=\"false\"");
        StringAssert.Contains(decorative, "stroke=\"currentColor\"");
        Assert.IsFalse(decorative.Contains("aria-label="));
        args[nameof(AppIcon.Label)] = "Llamada";
        var standalone = await Render<AppIcon>(args);
        StringAssert.Contains(standalone, "role=\"img\"");
        StringAssert.Contains(standalone, "aria-label=\"Llamada\"");
        Assert.IsFalse(standalone.Contains("aria-hidden="));
    }

    [TestMethod]
    public async Task Explicit_submission_and_busy_state_are_not_interchangeable()
    {
        var args = new Dictionary<string, object?>
        {
            [nameof(AppAction.Label)] = "Guardar",
            [nameof(AppAction.Icon)] = "save",
            [nameof(AppAction.Priority)] = AppAction.Kind.Primary
        };
        var idle = await Render<AppAction>(args);
        StringAssert.Contains(idle, "type=\"button\"");
        StringAssert.Contains(idle, "button-primary");
        StringAssert.Contains(idle, "aria-hidden=\"true\"");
        StringAssert.Contains(idle, ">Guardar</button>");
        Assert.IsFalse(idle.Contains(" disabled") || idle.Contains("aria-busy"));
        args[nameof(AppAction.Submit)] = true;
        args[nameof(AppAction.Busy)] = true;
        args[nameof(AppAction.BusyLabel)] = "Guardando";
        var pending = await Render<AppAction>(args);
        StringAssert.Contains(pending, "type=\"submit\"");
        StringAssert.Contains(pending, " disabled");
        StringAssert.Contains(pending, "aria-busy=\"true\"");
        StringAssert.Contains(pending, ">Guardando</button>");
    }

    [TestMethod]
    public async Task Pagination_preserves_context_and_disables_only_the_requested_direction()
    {
        var args = new Dictionary<string, object?>
        {
            [nameof(PageControls.PreviousLabel)] = "Anterior <Cuenta>",
            [nameof(PageControls.NextLabel)] = "Siguiente <Cuenta>",
            [nameof(PageControls.PreviousDisabled)] = true,
            [nameof(PageControls.NextDisabled)] = false
        };
        var html = await Render<PageControls>(args);
        var buttons = Regex.Matches(html, @"<button\b[^>]*>.*?</button>", RegexOptions.Singleline);
        Assert.AreEqual(2, buttons.Count);
        foreach (Match m in buttons)
        {
            StringAssert.Contains(m.Value, "type=\"button\"");
            StringAssert.Contains(m.Value, "button-small");
            StringAssert.Contains(m.Value, "<svg");
            StringAssert.Contains(m.Value, "&lt;Cuenta&gt;");
        }
        StringAssert.Contains(buttons[0].Value, " disabled");
        Assert.IsFalse(buttons[1].Value.Contains(" disabled"));
        StringAssert.Contains(WebUtility.HtmlDecode(buttons[1].Value), "Siguiente <Cuenta>");
    }
}
