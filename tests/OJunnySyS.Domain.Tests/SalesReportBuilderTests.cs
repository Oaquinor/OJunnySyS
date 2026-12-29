using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class SalesReportBuilderTests
{
    [TestMethod]
    public void Build_DeductsCreditNoteFromNetSalesMarginAndRefundMethod()
    {
        var tenantId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();
        var customer = new Customer(tenantId, "Ana", "Demo", "ana@example.test", "8095550101");
        var line = new SaleLine(Guid.NewGuid(), "SKU-REPORT", "Artículo", 50m, 2, .18m, 20m);
        var cashMethodId = Guid.NewGuid();
        var sale = new Sale(tenantId, "V-REPORT", customer, PaymentMethod.Cash, [line], Guid.NewGuid(), Guid.NewGuid(), .18m,
            Guid.NewGuid(), "MAIN", warehouseId);
        sale.RecordPayments([new PaymentAllocation(cashMethodId, "Efectivo", PaymentMethodType.Cash, 118m, Guid.NewGuid())]);
        var returnId = Guid.NewGuid();
        var returnLine = new SaleReturnLine(tenantId, Guid.NewGuid(), returnId, line.Id, line.ProductId,
            line.Sku, line.ProductName, 1, 1, line.UnitPrice, line.TaxRate, line.UnitCost);
        sale.RecordReturn(new SaleReturn(tenantId, returnId, sale.Id, "NC-REPORT", Guid.NewGuid(), [returnLine],
            0m, 59m, Guid.NewGuid(), "Transferencia", Guid.NewGuid(), PaymentMethodType.Transfer, null));

        var clock = new UtcBusinessClock();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var (start, end) = clock.GetUtcRange(today, today);
        var report = SalesReportBuilder.Build(today, today, start, end, [sale], clock);

        Assert.AreEqual(1, report.SalesCount);
        Assert.AreEqual(50m, report.Subtotal);
        Assert.AreEqual(9m, report.TaxAmount);
        Assert.AreEqual(59m, report.Total);
        Assert.AreEqual(1, report.TopProducts.Count);
        Assert.AreEqual(1, report.TopProducts[0].Quantity);
        Assert.AreEqual(50m, report.TopProducts[0].Revenue);
        Assert.AreEqual(20m, report.TopProducts[0].Cost);
        Assert.AreEqual(30m, report.TopProducts[0].GrossProfit);
        Assert.AreEqual(-59m, report.Payments.Single(x => x.Method == "Transferencia").Total);
        Assert.AreEqual(59m, report.Payments.Sum(x => x.Total), "El cobro neto excluye ventas a crédito y descuenta reembolsos.");
        Assert.AreEqual(59m, report.Customers!.Single().Total);
        Assert.AreEqual(59m, report.Warehouses!.Single().Total);
        Assert.AreEqual(59m, report.DailySales.Single().Total);
        Assert.AreEqual(2, report.Documents!.Count);
        Assert.AreEqual("V-REPORT", report.Documents[0].Number);
        Assert.AreEqual(118m, report.Documents[0].Total);
        Assert.AreEqual("NC-REPORT", report.Documents[1].Number);
        Assert.AreEqual(-59m, report.Documents[1].Total);
        Assert.AreEqual("V-REPORT", report.Documents[1].RelatedSaleNumber);
        Assert.AreEqual("Con devolución", report.Documents[0].Status);
        Assert.AreEqual("Reembolsada", report.Documents[1].Status);
    }

    [TestMethod]
    public void Build_ReportsDocumentLifecycleWithoutChangingFinancialTotals()
    {
        var tenantId = Guid.NewGuid();
        var customer = new Customer(tenantId, "Cliente", "Prueba", "qa@example.test", "8095550101");
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        Sale Create(string number) => new(tenantId, number, customer, PaymentMethod.Credit,
            [new SaleLine(Guid.NewGuid(), "SKU", "Artículo", 100m, 1)], null, Guid.NewGuid(),
            idempotencyKey: Guid.NewGuid(), warehouseId: Guid.NewGuid(), dueDate: date.AddDays(30));
        var issued = Create("V-EMITIDA");
        var applied = Create("V-APLICADA");
        var mixed = Create("V-MIXTA");
        var voided = Create("V-ANULADA");
        voided.Void();
        mixed.RecordReceivablePayment(new CustomerReceipt(tenantId, mixed.Id, customer.Id, Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), 70m, "Transferencia", PaymentMethodType.Transfer, null, Guid.NewGuid()));

        void Return(Sale sale, decimal credit, decimal refund)
        {
            var line = sale.Lines.Single();
            var id = Guid.NewGuid();
            var returnedLine = new SaleReturnLine(tenantId, Guid.NewGuid(), id, line.Id, line.ProductId,
                line.Sku, line.ProductName, 1, 1, line.UnitPrice, line.TaxRate, line.UnitCost);
            sale.RecordReturn(new SaleReturn(tenantId, id, sale.Id, "NC-" + sale.Number, Guid.NewGuid(),
                [returnedLine], credit, refund, refund > 0 ? Guid.NewGuid() : null,
                refund > 0 ? "Transferencia" : null, refund > 0 ? Guid.NewGuid() : null,
                refund > 0 ? PaymentMethodType.Transfer : null, null));
        }
        Return(applied, 100m, 0m);
        Return(mixed, 30m, 70m);

        var clock = new UtcBusinessClock();
        var (start, end) = clock.GetUtcRange(date.AddDays(-1), date.AddDays(1));
        var report = SalesReportBuilder.Build(date.AddDays(-1), date.AddDays(1), start, end,
            [issued, applied, mixed, voided], clock);
        Assert.AreEqual(3, report.SalesCount);
        Assert.AreEqual(100m, report.Total);
        var documents = report.Documents!.ToDictionary(x => x.Number);
        Assert.AreEqual("Emitida", documents["V-EMITIDA"].Status);
        Assert.AreEqual(100m, documents["V-EMITIDA"].Balance);
        Assert.AreEqual("Con devolución", documents["V-APLICADA"].Status);
        Assert.AreEqual("Aplicada", documents["NC-V-APLICADA"].Status);
        Assert.AreEqual("Aplicada y reembolsada", documents["NC-V-MIXTA"].Status);
        Assert.AreEqual(-70m, documents["NC-V-MIXTA"].Collected);
        Assert.IsFalse(documents.ContainsKey("V-ANULADA"));

        var reportWithAdvance = SalesReportBuilder.Build(date.AddDays(-1), date.AddDays(1), start, end,
            [issued, applied, mixed, voided], clock, new Dictionary<Guid, decimal> { [issued.Id] = 40m });
        var advancedDocument = reportWithAdvance.Documents!.Single(x => x.Number == "V-EMITIDA");
        Assert.AreEqual(40m, advancedDocument.AppliedAdvance);
        Assert.AreEqual(60m, advancedDocument.Balance);
        Assert.AreEqual(0m, advancedDocument.Collected);
        Assert.AreEqual(report.Total, reportWithAdvance.Total);
    }

    [TestMethod]
    public void ProductProfitability_DeductsReturnsAndMarksMarginPartialWhenCostIsUnknown()
    {
        var tenantId = Guid.NewGuid();
        var customer = new Customer(tenantId, "Ana", "Demo", "ana-profit@example.test", "8095550101");
        var costUnknownProductId = Guid.NewGuid();
        var fullyCostedProductId = Guid.NewGuid();
        var unknownCostLine = new SaleLine(costUnknownProductId, "SKU-UNKNOWN", "Costo no conocido", 50m, 2,
            unitCost: 20m, uncostedQuantity: 1);
        var fullyCostedLine = new SaleLine(fullyCostedProductId, "SKU-COSTED", "Costo conocido", 100m, 1,
            unitCost: 40m);
        var sale = new Sale(tenantId, "V-PROFIT", customer, PaymentMethod.Cash,
            [unknownCostLine, fullyCostedLine], Guid.NewGuid(), Guid.NewGuid(), idempotencyKey: Guid.NewGuid(), warehouseId: Guid.NewGuid());
        var returnId = Guid.NewGuid();
        var returnLine = new SaleReturnLine(tenantId, Guid.NewGuid(), returnId, unknownCostLine.Id, costUnknownProductId,
            unknownCostLine.Sku, unknownCostLine.ProductName, 1, 1, unknownCostLine.UnitPrice, unknownCostLine.TaxRate,
            unknownCostLine.UnitCost);
        sale.RecordReturn(new SaleReturn(tenantId, returnId, sale.Id, "NC-PROFIT", Guid.NewGuid(), [returnLine],
            receivableCredit: 50m, refundAmount: 0m, paymentMethodId: null, paymentMethodName: null,
            ledgerAccountId: null, paymentMethodType: null, cashSessionId: null));

        var clock = new UtcBusinessClock();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var (start, end) = clock.GetUtcRange(today, today);
        var report = ProductProfitabilityReportBuilder.Build(today, today, start, end, [sale]);
        var unknownCost = report.Items.Single(x => x.ProductId == costUnknownProductId);
        var fullyCosted = report.Items.Single(x => x.ProductId == fullyCostedProductId);

        Assert.AreEqual(3, report.UnitsSold);
        Assert.AreEqual(1, report.UnitsReturned);
        Assert.AreEqual(150m, report.NetRevenue);
        Assert.AreEqual(100m, fullyCosted.NetRevenue);
        Assert.AreEqual(40m, fullyCosted.KnownCostOfGoods);
        Assert.AreEqual(60m, fullyCosted.GrossProfit);
        Assert.AreEqual(60m, fullyCosted.GrossMarginPercent);
        Assert.AreEqual(1, unknownCost.NetUnits);
        Assert.AreEqual(1, unknownCost.UncostedUnits);
        Assert.IsNull(unknownCost.GrossMarginPercent, "El margen debe quedar parcial si hay unidades con costo desconocido.");
    }

    private sealed class UtcBusinessClock : IBusinessClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instantUtc) => instantUtc;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(DateOnly.FromDateTime(UtcNow.UtcDateTime), DateOnly.FromDateTime(UtcNow.UtcDateTime));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly startInclusive, DateOnly endInclusive) =>
            (new DateTimeOffset(startInclusive.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                new DateTimeOffset(endInclusive.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
    }
}
