using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Web.Components.Pages;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class DesignerSalesReconciliationTests
{
    [TestMethod]
    public async Task Thirty_day_designer_chart_and_csv_reconcile_the_same_real_report_contract()
    {
        var from = new DateOnly(2026, 12, 1);
        var to = from.AddDays(29);
        var clock = new FixedClock(to);
        var tenant = Guid.NewGuid();
        var warehouse = Guid.NewGuid();
        var customer = new Customer(tenant, "Cliente", "QA", "qa@example.invalid", "8095550101");
        var expected = new (int Day, decimal Total)[]
        {
            (0, 125.35m), (1, 75.10m), (3, 13.23m), (5, 100.01m), (7, 20m),
            (9, 65m), (11, 45m), (14, 0m), (15, 90m), (16, 10m), (18, -40.25m),
            (21, 30m), (27, 55m), (29, 5.02m)
        };
        var sales = new List<Sale>();
        var sequence = 0;

        Sale Issue(int day, decimal price)
        {
            var line = new SaleLine(Guid.NewGuid(), "QA", "Artículo QA", price, 1m, 0m);
            var sale = new Sale(tenant, $"V-QA-{++sequence}", customer, PaymentMethod.Credit, [line],
                null, Guid.NewGuid(), taxRate: 0m, idempotencyKey: Guid.NewGuid(), warehouseId: warehouse,
                dueDate: to.AddDays(30));
            SetDate(sale, from.AddDays(day));
            sales.Add(sale);
            return sale;
        }
        void Credit(Sale sale, int day)
        {
            var original = sale.Lines.Single();
            var id = Guid.NewGuid();
            var line = new SaleReturnLine(tenant, Guid.NewGuid(), id, original.Id, original.ProductId, original.Sku,
                original.ProductName, 1m, 0m, original.UnitPrice, original.TaxRate, original.UnitCost);
            var credit = new SaleReturn(tenant, id, sale.Id, $"NC-{sale.Number}", Guid.NewGuid(), [line],
                sale.Total, 0m, null, null, null, null, null);
            SetDate(credit, from.AddDays(day));
            sale.RecordReturn(credit);
        }
        foreach (var (day, amount) in expected.Where(x => x.Total > 0m)) Issue(day, amount);
        Credit(Issue(14, 24.50m), 14);      // Real movements on the day balance to zero.
        Credit(Issue(-2, 40.25m), 18);     // Historic sale produces a negative credit day in the range.
        Issue(30, 900m);                  // Outside the queried range.
        Issue(2, 500m).Void();             // Voided sale is not a movement in the report.
        var (start, end) = clock.GetUtcRange(from, to);

        // Same core builder used by Store.GetSalesReportAsync, with the unfiltered source the designer queries.
        var report = SalesReportBuilder.Build(from, to, start, end, sales, clock);
        Assert.AreEqual(593.46m, report.Total);
        CollectionAssert.AreEqual(expected.Select(x => new DailySalesSummary(from.AddDays(x.Day), x.Total)).ToArray(),
            report.DailySales.ToArray());
        Assert.AreEqual(279.77m, report.DailySales.TakeLast(10).Sum(x => x.Total), "The former truncated chart omitted 313.69.");
        Assert.AreEqual(report.Total, report.DailySales.Sum(x => x.Total));

        var csv = DesignerReportOutput.WriteSalesCsv(report.DailySales);
        var lines = csv.TrimStart('\uFEFF').Split("\r\n");
        Assert.AreEqual("Fecha,Total", lines[0]);
        Assert.AreEqual(expected.Length + 1, lines.Length);
        var exported = lines.Skip(1).Select(row => row.Split(',')).Select(columns => new DailySalesSummary(
            DateOnly.ParseExact(columns[0], "yyyy-MM-dd", CultureInfo.InvariantCulture),
            decimal.Parse(columns[1], CultureInfo.InvariantCulture))).ToArray();
        CollectionAssert.AreEqual(report.DailySales.ToArray(), exported);
        Assert.AreEqual(report.Total, exported.Sum(row => row.Total));
        var originalRows = report.DailySales.Select(row => $"{row.Date:yyyy-MM-dd},{row.Total.ToString(CultureInfo.InvariantCulture)}");
        Assert.AreEqual("\uFEFF" + string.Join("\r\n", new[] { "Fecha,Total" }.Concat(originalRows)), csv,
            "The CSV representation, including decimal scale, must retain the previous export format.");

        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var markup = await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<SalesTrend>(
            ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(SalesTrend.Items)] = report.DailySales,
                [nameof(SalesTrend.From)] = report.From, [nameof(SalesTrend.To)] = report.To,
                [nameof(SalesTrend.Currency)] = "USD", [nameof(SalesTrend.HeadingId)] = "designer-sales-trend-1"
            }))).ToHtmlString());

        StringAssert.Contains(markup, "id=\"designer-sales-trend-1\"");
        StringAssert.Contains(markup, "01/12/2026");
        StringAssert.Contains(markup, "30/12/2026");
        StringAssert.Contains(WebUtility.HtmlDecode(markup), DisplayFormat.Money(report.Total, "USD", showCents: true));
        Assert.AreEqual(expected.Length, markup.Split("<circle", StringSplitOptions.None).Length - 1);
        Assert.AreEqual(3, SalesTrendRenderingTests.ConnectedDays(markup),
            "Only adjacent dates 1-2 and 15-16-17 connect; all other gaps remain unknown.");
        Assert.AreEqual(1, markup.Split("fill=\"#ba5047\"", StringSplitOptions.None).Length - 1);
        Assert.AreEqual(expected.Length + 1, markup.Split("<tr>", StringSplitOptions.None).Length - 1);
        foreach (var row in report.DailySales)
            StringAssert.Contains(WebUtility.HtmlDecode(markup), DisplayFormat.Money(row.Total, "USD", showCents: true));
    }

    private static void SetDate(Entity entity, DateOnly date) =>
        typeof(Entity).GetProperty(nameof(Entity.CreatedAtUtc))!.SetValue(entity, new DateTimeOffset(date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(-4)));

    private sealed class FixedClock(DateOnly date) : IBusinessClock
    {
        private static readonly TimeSpan Offset = TimeSpan.FromHours(-4);
        public DateTimeOffset UtcNow => new(date.ToDateTime(new TimeOnly(12, 0)), Offset);
        public DateTimeOffset ToBusinessTime(DateTimeOffset instantUtc) => instantUtc.ToOffset(Offset);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(date, date);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly startInclusive, DateOnly endInclusive) =>
            (new DateTimeOffset(startInclusive.ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime(),
                new DateTimeOffset(endInclusive.AddDays(1).ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime());
    }
}
