using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Web.Components.Pages;
using OJunnySyS.Web.Identity;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class ElectronicFiscalRecovery66Tests
{
    [TestMethod]
    public Task A0263_PreparedAttemptOffersEmptyRecoveryWithoutSending() =>
        WithPage("32", async (renderer, root) =>
        {
            StringAssert.Contains(renderer.Content(root), "Preparado");
            Assert.IsFalse(RecoveryInputs(renderer, root).Any());
            await renderer.Button(root, "Recuperar TrackId").ClickAsync();
            AssertBlankRecovery(renderer, root);
            await RecoveryInputs(renderer, root).Single().ChangeAsync("   ");
            Assert.IsTrue(renderer.Button(root, "Consultar sin reenviar").Disabled);
        });

    [TestMethod]
    public Task A0261_CancelClearsTheDraftAndNeverQueriesOrResubmits() =>
        WithPage("32", async (renderer, root) =>
        {
            const string draft = "ENSAYO-66-LOCAL";
            await renderer.Button(root, "Recuperar TrackId").ClickAsync();
            await RecoveryInputs(renderer, root).Single().ChangeAsync(draft);
            Assert.AreEqual(draft, RecoveryInputs(renderer, root).Single().Attribute("value"));
            Assert.IsFalse(renderer.Button(root, "Consultar sin reenviar").Disabled);

            var cancel = renderer.Button(root, "Cancelar");
            Assert.AreEqual("button", cancel.Attribute("type"));
            await cancel.ClickAsync();
            Assert.IsFalse(RecoveryInputs(renderer, root).Any());
            Assert.IsFalse(renderer.Elements(root, "button").Any(e => e.Text == "Consultar sin reenviar"));
            await renderer.Button(root, "Recuperar TrackId").ClickAsync();
            AssertBlankRecovery(renderer, root);
        });

    [TestMethod]
    public Task A0263_CommercialApprovalDoesNotOfferTrackRecovery() =>
        WithPage("ACECF", (renderer, root) =>
        {
            StringAssert.Contains(renderer.Content(root), "Preparado");
            Assert.IsFalse(renderer.Elements(root, "button").Any(e => e.Text == "Recuperar TrackId"));
            Assert.IsFalse(RecoveryInputs(renderer, root).Any());
            return Task.CompletedTask;
        });

    [TestMethod]
    public Task A0254_ExternalPortalHasAnIsolatedDestinationAndAnAccessibleLabel() =>
        WithPage("32", (renderer, root) =>
        {
            var anchor = renderer.Elements(root, "a").Single(e => e.Text == "Abrir portal CerteCF");
            Assert.AreEqual("https://ecf.dgii.gov.do/certecf/", anchor.Attribute("href"));
            Assert.AreEqual("_blank", anchor.Attribute("target"));
            var rel = (anchor.Attribute("rel") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            CollectionAssert.Contains(rel, "noopener");
            CollectionAssert.Contains(rel, "noreferrer");
            Assert.AreEqual("Abrir portal CerteCF en otra pestaña", anchor.Attribute("aria-label"));
            return Task.CompletedTask;
        });

    private static IEnumerable<InteractionRenderer.Element> RecoveryInputs(InteractionRenderer renderer, int root) =>
        renderer.Elements(root, "input").Where(e => e.Attribute("id") == "recovery-track-id");

    private static void AssertBlankRecovery(InteractionRenderer renderer, int root)
    {
        var input = RecoveryInputs(renderer, root).Single();
        Assert.AreEqual("", input.Attribute("value") ?? "");
        Assert.AreEqual("off", input.Attribute("autocomplete"));
        Assert.AreEqual("120", input.Attribute("maxlength"));
        Assert.IsTrue(renderer.Button(root, "Consultar sin reenviar").Disabled);
    }

    private static async Task WithPage(string type, Func<InteractionRenderer, int, Task> run)
    {
        var tenant = new TenantContext();
        tenant.SetTenantId(Guid.NewGuid());
        var attempt = new ElectronicFiscalCertificationAttempt(tenant.GetRequiredTenantId(),
            "Escenario-66.xml", type, new string('A', 64), Guid.NewGuid());
        var calls = new List<string>();

        T Dependency<T>() where T : class
        {
            var api = DispatchProxy.Create<T, ReadOnlyFiscalProbe>();
            var probe = (ReadOnlyFiscalProbe)(object)api;
            probe.Calls = calls;
            probe.Attempt = attempt;
            return api;
        }

        var profile = new ElectronicFiscalProfileService(Dependency<IElectronicFiscalProfileRepository>(),
            Dependency<ISecretProtector>(), Dependency<IDgiiElectronicInvoicingGateway>(),
            Dependency<IDgiiConsumerInvoiceXmlBuilder>(), tenant);
        var certification = new ElectronicFiscalCertificationService(
            Dependency<IElectronicFiscalCertificationRepository>(), profile, tenant);
        var sequences = new ElectronicFiscalSequenceService(Dependency<IElectronicFiscalSequenceRepository>());
        var setup = new ServiceCollection().AddLogging().AddSingleton(profile).AddSingleton(certification)
            .AddSingleton(sequences).AddSingleton(Dependency<IBusinessClock>()).AddSingleton<IJSRuntime>(new NoBrowser());

        await using var services = setup.BuildServiceProvider();
        await using var renderer = new InteractionRenderer(services);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.Mount<ElectronicFiscalCertification>(new());
            StringAssert.Contains(renderer.Content(root), attempt.ScenarioName);
            await run(renderer, root);
        });

        // La página captura excepciones de servicio. Comprobar también todas las llamadas realizadas.
        CollectionAssert.AreEquivalent(new[]
        {
            "IElectronicFiscalProfileRepository.GetAsync",
            "IElectronicFiscalCertificationRepository.GetRecentAsync",
            "IElectronicFiscalSequenceRepository.GetAsync"
        }, calls.ToArray());
        Assert.AreEqual(ElectronicFiscalCertificationStatus.Prepared, attempt.Status);
        Assert.IsNull(attempt.TrackId);
        Assert.AreEqual(0, attempt.SubmissionAttempts);
        Assert.IsNull(attempt.LastCheckedAtUtc);
    }

    public class ReadOnlyFiscalProbe : DispatchProxy
    {
        public List<string> Calls { get; set; } = null!;
        public ElectronicFiscalCertificationAttempt Attempt { get; set; } = null!;

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var method = $"{targetMethod!.DeclaringType!.Name}.{targetMethod.Name}";
            Calls.Add(method);
            return method switch
            {
                "IElectronicFiscalProfileRepository.GetAsync" => Task.FromResult<ElectronicFiscalProfile?>(null),
                "IElectronicFiscalCertificationRepository.GetRecentAsync" =>
                    Task.FromResult<IReadOnlyList<ElectronicFiscalCertificationAttempt>>([Attempt]),
                "IElectronicFiscalSequenceRepository.GetAsync" =>
                    Task.FromResult<IReadOnlyList<ElectronicFiscalSequence>>([]),
                _ => throw new InvalidOperationException("Operación fuera del ensayo de lectura: " + method)
            };
        }
    }

    // El InputFile de la misma página se monta, pero no selecciona ni lee ningún archivo.
    private sealed class NoBrowser : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Assert.AreEqual("Blazor._internal.InputFile.init", identifier);
            return ValueTask.FromResult(default(TValue)!);
        }
    }
}
