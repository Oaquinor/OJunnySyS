using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Reporting;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class DashboardWidgetPreferenceServiceTests
{
    [TestMethod]
    public async Task GetWithoutSavedLayout_ReturnsAllWidgetsVisibleInDefaultOrder()
    {
        var service = new DashboardWidgetPreferenceService(new StubRepository());

        var layout = await service.GetAsync();

        Assert.AreEqual(DashboardWidgetKeys.All.Count, layout.Count);
        CollectionAssert.AreEqual(DashboardWidgetKeys.All.ToArray(), layout.Select(x => x.WidgetKey).ToArray());
        Assert.IsTrue(layout.All(x => x.IsVisible));
    }

    [TestMethod]
    public async Task SaveLayout_AcceptsUniqueWidgetsAndConsecutivePositions()
    {
        var repository = new StubRepository();
        var service = new DashboardWidgetPreferenceService(repository);
        var layout = DashboardWidgetKeys.All.Select((key, index) => new DashboardWidgetPreferenceDto(key, key, index + 1, index != 1)).ToArray();

        await service.SaveAsync(layout);

        Assert.AreEqual(4, repository.Saved.Count);
        Assert.IsFalse(repository.Saved.Single(x => x.WidgetKey == DashboardWidgetKeys.DailySales).IsVisible);
    }

    [TestMethod]
    public async Task SaveLayout_RejectsDuplicateOrUnknownWidgets()
    {
        var service = new DashboardWidgetPreferenceService(new StubRepository());
        var invalid = DashboardWidgetKeys.All.Select((key, index) => new DashboardWidgetPreferenceDto(
            index == 0 ? DashboardWidgetKeys.DailySales : key, key, index + 1, true)).ToArray();

        await AssertDomainExceptionAsync(() => service.SaveAsync(invalid));
    }

    [TestMethod]
    public async Task SaveLayout_RequiresAtLeastOneVisibleWidget()
    {
        var service = new DashboardWidgetPreferenceService(new StubRepository());
        var hidden = DashboardWidgetKeys.All.Select((key, index) => new DashboardWidgetPreferenceDto(key, key, index + 1, false)).ToArray();

        await AssertDomainExceptionAsync(() => service.SaveAsync(hidden));
    }

    private static async Task AssertDomainExceptionAsync(Func<Task> action)
    {
        try { await action(); }
        catch (DomainException) { return; }
        Assert.Fail("Se esperaba una excepción de dominio.");
    }

    private sealed class StubRepository : IDashboardWidgetPreferenceRepository
    {
        public IReadOnlyCollection<DashboardWidgetPreferenceSetting> Saved { get; private set; } = [];

        public Task<IReadOnlyList<DashboardWidgetPreference>> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DashboardWidgetPreference>>([]);

        public Task SaveAsync(IReadOnlyCollection<DashboardWidgetPreferenceSetting> settings, CancellationToken cancellationToken = default)
        {
            Saved = settings;
            return Task.CompletedTask;
        }

        public Task ResetAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
