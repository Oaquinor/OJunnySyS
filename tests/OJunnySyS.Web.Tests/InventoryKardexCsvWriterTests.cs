using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Web.Presentation;
namespace OJunnySyS.Web.Tests;
[TestClass]
public sealed class InventoryKardexCsvWriterTests
{
    [TestMethod]
    public void Export_distinguishes_unknown_zero_partial_and_signed_value_with_range_totals()
    {
        var now = new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
        InventoryKardexMovement[] entries =
        [
            new(Guid.NewGuid(), now, InventoryMovementType.TransferIn, 3m, 3m, "Transferencia"),
            new(Guid.NewGuid(), now, InventoryMovementType.PurchaseReceipt, 1m, 4m, "Compra cero", 0m, 1m, 0m, Guid.NewGuid()),
            new(Guid.NewGuid(), now, InventoryMovementType.Sale, -2m, 2m, "Venta parcial", 12.3456m, 1m, 12.35m, Guid.NewGuid())
        ];
        var report = new InventoryKardexPageData(Guid.NewGuid(), "SKU", "Producto", Guid.NewGuid(), "Principal", new DateOnly(2026,12,28), new DateOnly(2026,12,28), 0m, 2m, entries, 1, 50, 3, 2, 6m, 2m, 0m, 12.35m);
        var csv = Encoding.UTF8.GetString(InventoryKardexCsvWriter.Write(report, new Clock()));
        StringAssert.Contains(csv, "\"Transferencia\",3,0,3,,,,Sin evidencia,");
        StringAssert.Contains(csv, "\"Compra cero\",1,0,4,0,1,0,Con evidencia,");
        StringAssert.Contains(csv, "\"Venta parcial\",0,2,2,12.3456,1,-12.35,Cobertura parcial,");
        StringAssert.Contains(csv, "Movimientos con evidencia,2,Total,3");
        StringAssert.Contains(csv, "Entradas conocidas,0,Salidas conocidas,12.35");
    }
    private sealed class Clock : IBusinessClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant.ToOffset(TimeSpan.FromHours(-4));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(DateOnly.FromDateTime(UtcNow.DateTime), DateOnly.FromDateTime(UtcNow.DateTime));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) => (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-4)), new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-4)));
    }
}
