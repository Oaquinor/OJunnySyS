using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Web.Components.Pages;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class TerminalReadLifetime66Tests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Leaving_terminal_configuration_stops_the_sequence_even_if_the_provider_ignores_cancellation(bool honorsToken)
    {
        var probe = new PendingRead(honorsToken);
        using var page = new PageProbe();
        var type = typeof(PosRegisters);
        const BindingFlags injected = BindingFlags.Instance | BindingFlags.NonPublic;
        type.GetProperty("WarehouseService", injected)!.SetValue(page, new WarehouseService(probe));
        type.GetProperty("Logger", injected)!.SetValue(page, NullLogger<PosRegisters>.Instance);

        var load = page.Initialize();
        Assert.IsFalse(load.IsCompleted);
        Assert.IsTrue(probe.Token.CanBeCanceled);
        page.Dispose();
        Assert.IsTrue(probe.Token.IsCancellationRequested);
        probe.Result.TrySetResult([]);
        await load.WaitAsync(TimeSpan.FromSeconds(3));
        // Ningún otro servicio está configurado. Llamarlo habría mostrado el error de carga.
        Assert.IsNull(type.GetField("_error", injected)!.GetValue(page));
    }

    private sealed class PageProbe : PosRegisters
    {
        public Task Initialize() => base.OnInitializedAsync();
    }

    private sealed class PendingRead(bool honorsToken) : IWarehouseRepository
    {
        public CancellationToken Token { get; private set; }
        public TaskCompletionSource<IReadOnlyList<Warehouse>> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<Warehouse>> GetWarehousesAsync(bool includeInactive, CancellationToken cancellationToken = default)
        {
            Token = cancellationToken;
            return honorsToken ? Result.Task.WaitAsync(cancellationToken) : Result.Task;
        }

        public Task<Warehouse> CreateWarehouseAsync(string code, string name, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Warehouse> UpdateWarehouseAsync(Guid id, string name, long expectedRevision, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Warehouse> SetWarehouseActiveAsync(Guid id, bool isActive, long expectedRevision, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
