using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Crm;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class CrmFollowUpTests
{
    private readonly Guid _customer = Guid.NewGuid(), _opportunity = Guid.NewGuid(), _owner = Guid.NewGuid();
    private readonly DateOnly _today = new(2026, 12, 31);

    private OpportunityDto Item() => new(_opportunity, _customer, "Cliente de prueba", "Renovación", 450m,
        null, "Revisar el alcance", OpportunityStage.Proposal, DateTimeOffset.UnixEpoch, _owner);

    private CrmActivityDto TaskRow() => new(Guid.NewGuid(), _customer, "Cliente de prueba", _opportunity, _owner,
        CrmActivityKind.Task, "Visita", null, DateTimeOffset.UnixEpoch, null, null);

    [TestMethod]
    public void Tomorrow_and_active_owner_are_suggested_without_changing_source()
    {
        var item = Item();
        var draft = CrmFollowUp.Prepare(item, _today, [new(_owner, "Equipo de prueba")]);
        Assert.AreEqual("Revisar propuesta · Renovación", draft.Subject);
        Assert.AreEqual(new DateOnly(2027, 1, 1), draft.Due);
        Assert.AreEqual(_owner, draft.Assignee);
        StringAssert.Contains(draft.Details, "Revisar el alcance");
        Assert.IsNull(item.ExpectedCloseDate);
    }

    [TestMethod]
    public void Due_or_overdue_items_use_today_without_assigning_an_inactive_member()
    {
        foreach (var date in new[] { _today.AddDays(-3), _today })
        {
            var draft = CrmFollowUp.Prepare(Item() with { ExpectedCloseDate = date }, _today, []);
            Assert.AreEqual(_today, draft.Due);
            Assert.IsNull(draft.Assignee);
            StringAssert.Contains(draft.Details, date.ToString("dd/MM/yyyy"));
        }
    }

    [TestMethod]
    public void Long_input_fits_activity_limits_and_preserves_whole_surrogate_pairs()
    {
        var title = new string('a', 159 - "Revisar propuesta · ".Length) + "📦último";
        var draft = CrmFollowUp.Prepare(Item() with { Title = title, Description = new string('b', 2000) }, _today, []);
        Assert.IsTrue(draft.Subject.Length <= 160);
        Assert.IsFalse(char.IsHighSurrogate(draft.Subject[^2]));
        Assert.AreEqual(2000, draft.Details.Length);
        StringAssert.EndsWith(draft.Subject, "…");
    }

    [TestMethod]
    public async Task Finds_matching_open_task_after_first_page_and_excludes_unrelated_or_completed_tasks()
    {
        var expected = TaskRow();
        var visited = new List<int>();
        Task<CrmActivityPageDto> Load(int page)
        {
            visited.Add(page);
            CrmActivityDto[] items = page == 1
                ? [TaskRow() with { CustomerId = Guid.NewGuid() }, TaskRow() with { OpportunityId = Guid.NewGuid() },
                   TaskRow() with { CompletedAtUtc = DateTimeOffset.UnixEpoch }, TaskRow() with { Kind = CrmActivityKind.Note }]
                : [expected];
            return Task.FromResult(new CrmActivityPageDto(items, 5, 5, page, 4));
        }
        var match = await CrmFollowUp.FindOpenAsync(_customer, _opportunity, null, Load);
        Assert.AreEqual(expected.Id, match?.Id);
        CollectionAssert.AreEqual(new[] { 1, 2 }, visited);
    }

    [TestMethod]
    public async Task Agenda_requires_exact_customer_and_task_even_when_another_open_task_exists()
    {
        var row = TaskRow();
        Task<CrmActivityPageDto> Load(int page) => Task.FromResult(new CrmActivityPageDto([row], 1, 1, page, 100));
        Assert.IsNull(await CrmFollowUp.FindOpenAsync(_customer, null, Guid.NewGuid(), Load));
        Assert.IsNull(await CrmFollowUp.FindOpenAsync(Guid.NewGuid(), null, row.Id, Load));
        Assert.AreEqual(row.Id, (await CrmFollowUp.FindOpenAsync(_customer, null, row.Id, Load))?.Id);
    }
}
