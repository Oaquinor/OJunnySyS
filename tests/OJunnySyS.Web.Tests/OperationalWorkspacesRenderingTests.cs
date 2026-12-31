using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.HumanResources;
using OJunnySyS.Web.Components.Pages;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class OperationalWorkspacesRenderingTests
{
    [TestMethod]
    public async Task Recruitment_report_reconciles_stage_groups_and_offers_scoped_detail()
    {
        var job = new Vacancy(Guid.NewGuid(), "Análisis", 3);
        var first = new Candidacy(job, "Prueba Uno", "a@example.test");
        var second = new Candidacy(job, "Prueba Dos", "b@example.test");
        var third = new Candidacy(job, "Prueba Tres", "c@example.test");
        third.Advance(Guid.NewGuid(), HiringStage.Postulación, HiringStage.Entrevista, "Prueba", null);
        var board = Board([job], [first, second, third]);
        var html = await RenderAsync<RecruitmentReport>(board, true);
        StringAssert.Contains(html, "data-report-count=\"3\"");
        StringAssert.Contains(html, "data-count=\"2\"");
        StringAssert.Contains(html, "data-count=\"1\"");
        StringAssert.Contains(html, "2 de 3");
        StringAssert.Contains(html, "1 de 3");
        StringAssert.Contains(html, "Ver candidatura de Prueba Tres");
        StringAssert.Contains(html, "Limpiar filtros del informe");
        Assert.IsFalse(html.Contains("@example.test", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task Empty_board_distinguishes_first_use_from_filtered_results()
    {
        var empty = Board([], []);
        var report = await RenderAsync<RecruitmentReport>(empty);
        StringAssert.Contains(report, "data-report-count=\"0\"");
        StringAssert.Contains(report, "Aún no hay postulaciones registradas");
        Assert.IsFalse(report.Contains("<meter", StringComparison.Ordinal));
        var queue = await RenderAsync<SelectionQueue>(empty);
        StringAssert.Contains(queue, "Aún no hay candidaturas registradas");
        Assert.IsFalse(queue.Contains("Abrir expediente", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task Queue_preserves_pending_filter_while_report_counts_all_applicants()
    {
        var job = new Vacancy(Guid.NewGuid(), "Logística", 2);
        var pending = new Candidacy(job, "Pendiente", "a@example.test");
        var closed = new Candidacy(job, "Finalizada", "b@example.test");
        closed.Advance(Guid.NewGuid(), HiringStage.Postulación, HiringStage.Descartada, "Prueba", null);
        var board = Board([job], [pending, closed]);
        var queue = await RenderAsync<SelectionQueue>(board);
        StringAssert.Contains(queue, "Abrir expediente");
        StringAssert.Contains(queue, "Programar entrevista");
        Assert.IsFalse(queue.Contains(">Finalizada<", StringComparison.Ordinal));
        var report = await RenderAsync<RecruitmentReport>(board);
        StringAssert.Contains(report, "data-report-count=\"2\"");
        StringAssert.Contains(report, "Finalizada");
        Assert.IsFalse(report.Contains("Ver candidatura de", StringComparison.Ordinal));
    }

    private static RecruitmentBoard Board(IReadOnlyList<Vacancy> jobs, IReadOnlyList<Candidacy> applicants)
        => new(jobs, applicants, [], [], false, false, false, "UTC", [], [], [], [], []);

    private static async Task<string> RenderAsync<T>(RecruitmentBoard board, bool link = false) where T : IComponent
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = new Dictionary<string, object?> { ["Board"] = board };
            if (link) parameters["OnOpen"] = EventCallback.Factory.Create<Candidacy>(board, (Candidacy _) => { });
            var result = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(result.ToHtmlString());
        });
    }
}
