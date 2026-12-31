using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Features.CustomFields;
using OJunnySyS.Web.Components.Pages;
using OJunnySyS.Web.Components.Shared;
using OJunnySyS.Web.Identity;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class RetryInteraction64Tests
{
    [TestMethod]
    public async Task A0527_Recruitment_RetriesFailedBoardLoad()
    {
        var repository = DispatchProxy.Create<IRecruitmentRepository, ReadProbe>();
        var probe = (ReadProbe)(object)repository;
        probe.Read = (method, _) => method == nameof(IRecruitmentRepository.LoadAsync)
            ? Task.FromResult(new RecruitmentBoard([], [], [], [], false, false, false, "UTC", [], [], [], [], []))
            : throw new InvalidOperationException(method);
        var services = new ServiceCollection().AddLogging().AddSingleton(repository);
        await Retry<Recruitment>(services, new(), "Reintentar",
            "Actualiza las candidaturas antes de repetir la operación.", "Aún no hay vacantes disponibles para consultar.");
        Assert.AreEqual(2, probe.Calls.Count);
        Assert.IsTrue(probe.Calls.All(x => x.Name == nameof(IRecruitmentRepository.LoadAsync)));
    }

    [TestMethod]
    public async Task A0823_CustomFields_RetriesSameProductWithoutSaving()
    {
        var repository = DispatchProxy.Create<ICustomFieldRepository, ReadProbe>();
        var probe = (ReadProbe)(object)repository;
        var id = Guid.NewGuid();
        var tenant = new TenantContext();
        tenant.SetTenantId(Guid.NewGuid());
        IReadOnlyList<CustomFieldValueDto> fields = [
            new(Guid.NewGuid(), "SERIE", "Serie de ensayo", CustomFieldDataType.Text, false, [], "Serie local 64", 1)
        ];
        probe.Read = (method, _) => method == nameof(ICustomFieldRepository.GetValuesAsync)
            ? Task.FromResult(fields) : throw new InvalidOperationException(method);
        var services = new ServiceCollection().AddLogging().AddSingleton(new CustomFieldService(repository, tenant));
        await Retry<CustomFieldsEditor>(services, new()
        {
            [nameof(CustomFieldsEditor.EntityType)] = CustomFieldEntityType.Product,
            [nameof(CustomFieldsEditor.EntityId)] = id,
            [nameof(CustomFieldsEditor.CanEdit)] = false
        }, "Reintentar carga de atributos", "No se pudieron cargar los atributos personalizados.", "Serie local 64");
        Assert.AreEqual(2, probe.Calls.Count);
        foreach (var call in probe.Calls)
        {
            Assert.AreEqual(nameof(ICustomFieldRepository.GetValuesAsync), call.Name);
            Assert.AreEqual(CustomFieldEntityType.Product, (CustomFieldEntityType)call.Args[0]!);
            Assert.AreEqual(id, (Guid)call.Args[1]!);
        }
    }

    [TestMethod]
    public async Task A0828_Lookup_RetriesTheSamePageAndRendersTheReturnedOption()
    {
        var calls = new List<(string? Query, int Page, int Size)>();
        var item = new Interviewer(Guid.NewGuid(), "Persona local 64");
        Task<PagedResult<Interviewer>> Load(string? query, int page, int size, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            calls.Add((query, page, size));
            return calls.Count == 1
                ? Task.FromException<PagedResult<Interviewer>>(new IOException("Ensayo local"))
                : Task.FromResult(new PagedResult<Interviewer>([item], 1, size, 1));
        }
        await Retry<PagedSearchLookup<Interviewer>>(new ServiceCollection().AddLogging(), new()
        {
            ["InputId"] = "lookup-retry64",
            ["EntityName"] = "entrevistadores",
            ["LoadPageAsync"] = (Func<string?, int, int, CancellationToken, Task<PagedResult<Interviewer>>>)Load,
            ["GetId"] = (Func<Interviewer, Guid>)(x => x.Id),
            ["GetLabel"] = (Func<Interviewer, string>)(x => x.Name)
        }, "Reintentar", "No se pudo cargar entrevistadores. Inténtalo de nuevo.", item.Name);
        Assert.AreEqual(2, calls.Count);
        Assert.AreEqual(1, calls[0].Page);
        Assert.AreEqual(25, calls[0].Size);
        Assert.AreEqual(calls[0], calls[1]);
    }

    // Fallo en la frontera de lectura local. No hay DbContext, servicios externos ni mutaciones.
    public class ReadProbe : DispatchProxy
    {
        public List<(string Name, object?[] Args)> Calls { get; } = [];
        public Func<string, object?[], object> Read { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var name = targetMethod!.Name;
            Calls.Add((name, args ?? []));
            if (Calls.Count == 1) throw new IOException("Ensayo local");
            return Read(name, args ?? []);
        }
    }

    private static async Task Retry<T>(IServiceCollection registrations, Dictionary<string, object?> parameters,
        string label, string failure, string recovered) where T : IComponent
    {
        await using var services = registrations.BuildServiceProvider();
        await using var renderer = new InteractionRenderer(services);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.Mount<T>(parameters);
            var before = renderer.Content(root);
            StringAssert.Contains(before, failure);
            StringAssert.Contains(before, label);
            Assert.IsFalse(before.Contains(recovered, StringComparison.Ordinal));
            await renderer.Button(root, label).ClickAsync();
            var after = renderer.Content(root);
            StringAssert.Contains(after, recovered);
            Assert.IsFalse(after.Contains(failure, StringComparison.Ordinal));
            Assert.IsFalse(after.Contains(label, StringComparison.Ordinal));
        });
    }
}
