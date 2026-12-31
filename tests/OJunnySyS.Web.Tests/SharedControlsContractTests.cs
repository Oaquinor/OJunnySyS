using System.Text.RegularExpressions;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class SharedControlsContractTests
{
    private static string SourceRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "OJunnySyS.slnx"))) folder = folder.Parent;
        return Path.Combine(folder!.FullName, "src");
    }

    [TestMethod]
    public void Screens_share_pagination_and_bind_currency_from_state()
    {
        var offenders = new List<string>();
        foreach (var path in Directory.EnumerateFiles(SourceRoot(), "*.razor", SearchOption.AllDirectories))
        {
            if (path.Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj")) continue;
            var markup = File.ReadAllText(path);
            if (Regex.IsMatch(markup, @"Anterior\s*</button>\s*<button\b(?:(?!</button>).)*?Siguiente\s*</button>", RegexOptions.Singleline))
                offenders.Add($"{Path.GetFileName(path)} requiere PageControls");
            if (Regex.IsMatch(markup, "Currency(Code)?=\"_[a-zA-Z]+\""))
                offenders.Add($"{Path.GetFileName(path)} debe enlazar la moneda mediante @");
        }
        Assert.AreEqual(0, offenders.Count, string.Join(Environment.NewLine, offenders));
    }

    [TestMethod]
    public void Shared_actions_have_an_intent_and_use_the_standard_scale()
    {
        var shared = Path.Combine(SourceRoot(), "OJunnySyS.UI", "Components", "Shared");
        var action = File.ReadAllText(Path.Combine(shared, "AppAction.razor"));
        StringAssert.Contains(action, "<AppIcon ");
        StringAssert.Contains(action, "Disabled || Busy");
        StringAssert.Contains(action, "Submit ? \"submit\" : \"button\"");
        var css = File.ReadAllText(Path.Combine(SourceRoot(), "OJunnySyS.Web", "wwwroot", "workspace-ui.css"));
        foreach (var name in new[] {"line", "field", "command", "confirm"})
            StringAssert.Contains(css, $"var(--ui-{name})");
        StringAssert.Contains(css, "any-pointer:coarse");
        StringAssert.Contains(css, ".search-control:focus-within");
    }
}
