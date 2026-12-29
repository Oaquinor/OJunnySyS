using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfSalesRepository
{

    public async Task<Sale> ReturnSaleAsync(Guid saleId, Guid actorId, CreateSaleReturnRequest request, CancellationToken cancellationToken = default)
    {
        if (actorId == Guid.Empty || request.IdempotencyKey == Guid.Empty || request.Lines.Count is < 1 or > 200 || request.Lines.Any(x => x.SaleLineId == Guid.Empty || x.Quantity <= 0))
            throw new DomainException("La solicitud de devolución debe incluir usuario, clave y cantidades válidas.");
        if (request.Lines.Select(x => x.SaleLineId).Distinct().Count() != request.Lines.Count)
            throw new DomainException("Cada artículo vendido debe aparecer una sola vez en la devolución.");
        var tenantId = tenantContext.GetRequiredTenantId();
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE TenantId = {tenantId} AND Code = {registerCode} AND IsActive = 1 FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El terminal seleccionado no existe o está inactivo.");
        await PosRegisterAccess.EnsureUserCanUseAsync(db, tenantId, register.Id, actorId, cancellationToken);
        var sale = await db.Sales.FromSqlInterpolated($"SELECT * FROM Sales WHERE TenantId = {tenantId} AND Id = {saleId} FOR UPDATE")
            .AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).ThenInclude(x => x.Lines)
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La venta no existe en esta empresa.");
        var priorReturn = await db.SaleReturns.AsNoTracking().Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (priorReturn is not null)
        {
            EnsureSameSaleReturn(priorReturn, saleId, request);
            await transaction.CommitAsync(cancellationToken);
            return sale;
        }
        if (sale.Status != SaleStatus.Completed) throw new DomainException("No se puede devolver una venta anulada.");

        var linesById = sale.Lines.ToDictionary(x => x.Id);
        var priorReturnLines = sale.Returns.SelectMany(x => x.Lines).GroupBy(x => x.SaleLineId).ToDictionary(x => x.Key, x => x.ToArray());
        var returnId = Guid.NewGuid();
        var returnLines = new List<SaleReturnLine>(request.Lines.Count);
        foreach (var requested in request.Lines)
        {
            if (!linesById.TryGetValue(requested.SaleLineId, out var original)) throw new DomainException("Uno de los artículos no pertenece a la venta seleccionada.");
            var priorLines = priorReturnLines.GetValueOrDefault(original.Id) ?? [];
            var alreadyReturned = priorLines.Sum(x => x.Quantity);
            if (requested.Quantity > original.Quantity - alreadyReturned) throw new DomainException($"La cantidad a devolver supera lo vendido de {original.ProductName}.");
            var remainingUncosted = Math.Max(0, original.UncostedQuantity - alreadyReturned);
            var uncostedQuantity = Math.Min(requested.Quantity, remainingUncosted);
            var costedQuantity = requested.Quantity - uncostedQuantity;
            var cumulativeQuantity = alreadyReturned + requested.Quantity;
            var (cumulativeSubtotal, cumulativeTax) = ReturnAllocation.Cumulative(
                original.Quantity, cumulativeQuantity, original.LineTotal, original.TaxAmount);
            var returnSubtotal = cumulativeSubtotal - priorLines.Sum(x => x.LineTotal);
            var returnTax = cumulativeTax - priorLines.Sum(x => x.TaxAmount);
            var cumulativeCost = decimal.Round(original.UnitCost * (priorLines.Sum(x => x.CostedQuantity) + costedQuantity),
                2, MidpointRounding.AwayFromZero);
            var returnCost = cumulativeCost - priorLines.Sum(x => x.CostTotal);
            returnLines.Add(new SaleReturnLine(tenantId, Guid.NewGuid(), returnId, original.Id, original.ProductId, original.Sku,
                original.ProductName, requested.Quantity, costedQuantity, original.UnitPrice, original.TaxRate, original.UnitCost,
                original.DiscountPercent, returnSubtotal, returnTax, requested.IsDamaged, returnCost));
        }
        var subtotal = returnLines.Sum(x => x.LineTotal);
        var taxes = returnLines.Sum(x => x.TaxAmount);
        var returnTotal = decimal.Round(subtotal + taxes, 2, MidpointRounding.AwayFromZero);
        var fiscalCreditNoteNcf = sale.FiscalNcf is null ? null : await FiscalSequenceAllocator.IssueNcfAsync(db, tenantId, "B04",
            DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime), cancellationToken);
        var advanceCredits = await db.CustomerAdvanceApplications.AsNoTracking().Where(x => x.SaleId == sale.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        var receivableCredit = Math.Min(returnTotal, sale.BalanceDue - advanceCredits);
        var refundAmount = decimal.Round(returnTotal - receivableCredit, 2, MidpointRounding.AwayFromZero);

        TenantPaymentMethod? refundMethod = null;
        CashSession? cashSession = null;
        if (refundAmount > 0)
        {
            if (request.RefundPaymentMethodId is not { } methodId) throw new DomainException("Selecciona el medio de pago para devolver el importe pagado.");
            refundMethod = await db.TenantPaymentMethods.SingleOrDefaultAsync(x => x.Id == methodId && x.IsActive, cancellationToken)
                ?? throw new DomainException("El medio de reembolso no existe o está inactivo.");
            if (refundMethod.LedgerAccountId is not { } accountId) throw new DomainException("Configura la cuenta contable del medio de reembolso.");
            var refundAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.IsActive &&
                x.Type == AccountType.Asset && x.Code.StartsWith("10"), cancellationToken);
            if (refundAccount is null) throw new DomainException("La cuenta contable del reembolso debe ser una cuenta activa de efectivo, banco o saldo de pago.");
            if (refundMethod.Type == PaymentMethodType.Cash)
                cashSession = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE TenantId = {tenantId} AND RegisterCode = {registerCode} AND Status = {(int)CashSessionStatus.Open} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                    ?? throw new DomainException("Abre el turno de caja del terminal antes de devolver efectivo.");
        }

        if (returnLines.Any(r => !r.IsDamaged && sale.Lines.Any(l => l.ProductId == r.ProductId && l.DiningRecipeId != null)))
            throw new DomainException("Un plato preparado no puede reingresar como producto vendible. Revisa el destino de la devolución.");
        foreach (var line in returnLines.Where(x => !x.IsDamaged))
        {
            var product = await db.Products.FromSqlInterpolated($"SELECT * FROM Products WHERE TenantId = {tenantId} AND Id = {line.ProductId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("El producto de la venta ya no existe en el catálogo.");
            var warehouseStock = await db.WarehouseStocks.FromSqlInterpolated($"SELECT * FROM WarehouseStocks WHERE TenantId = {tenantId} AND WarehouseId = {sale.WarehouseId} AND ProductId = {line.ProductId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("No existe saldo de inventario para el almacén original de la venta.");
            warehouseStock.Adjust(line.Quantity);
            product.RestockReturnedInventory(line.Quantity, line.CostedQuantity, line.UnitCost);
            db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.SaleReturn, line.Quantity,
                warehouseStock.Quantity, $"Devolución {sale.Number}", sale.WarehouseId, line.UnitCost, line.CostedQuantity, line.CostTotal, returnId));
        }

        var creditNote = new SaleReturn(tenantId, returnId, sale.Id,
            register.NextReturnNumber(), request.IdempotencyKey, returnLines,
            receivableCredit, refundAmount, refundMethod?.Id, refundMethod?.Name, refundMethod?.LedgerAccountId,
            refundMethod?.Type, cashSession?.Id, fiscalCreditNoteNcf, fiscalCreditNoteNcf is null ? null : sale.FiscalNcf);
        sale.RecordReturn(creditNote, advanceCredits);
        db.SaleReturns.Add(creditNote);
        if (creditNote.Total > 0 || creditNote.Lines.Sum(x => x.CostTotal) > 0)
            await PostSaleReturnJournalEntryAsync(db, tenantId, sale, creditNote, actorId, cancellationToken);
        if (cashSession is not null) db.CashMovements.Add(new CashMovement(tenantId, cashSession.Id, actorId, CashMovementKind.CashOut,
            refundAmount, $"Reembolso · {creditNote.Number}", number: register.NextCashExpenseNumber()));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return sale;
    }

    private async Task PostSaleReturnJournalEntryAsync(StoreDbContext db, Guid tenantId, Sale sale, SaleReturn creditNote, Guid actorId, CancellationToken ct)
    {
        var codes = new[] { "1100", "1200", "2100", "4000", "5000" };
        var damagedCost = creditNote.Lines.Where(x => x.IsDamaged).Sum(x => x.CostTotal);
        if (damagedCost > 0) codes = [.. codes, "6000"];
        var accounts = await db.ChartAccounts.Where(x => x.IsActive && (codes.Contains(x.Code) || x.Id == creditNote.LedgerAccountId)).ToListAsync(ct);
        var byCode = accounts.ToDictionary(x => x.Code);
        var byId = accounts.ToDictionary(x => x.Id);
        if (codes.Except(byCode.Keys).Any() || (damagedCost > 0 && byCode["6000"].Type != AccountType.Expense) ||
            (creditNote.LedgerAccountId is { } refundAccountId && !byId.ContainsKey(refundAccountId)))
            throw new DomainException("Faltan las cuentas contables necesarias para emitir la nota de crédito.");
        var costCenter = await (from line in db.JournalEntryLines.AsNoTracking()
                                join entry in db.JournalEntries.AsNoTracking() on new { line.TenantId, line.JournalEntryId } equals new { entry.TenantId, JournalEntryId = entry.Id }
                                where entry.SourceType == "SALE" && entry.SourceId == sale.Id
                                orderby line.AccountCode, line.Id
                                select new { line.CostCenterId, line.CostCenterCode, line.CostCenterName }).FirstOrDefaultAsync(ct);
        var lines = new List<JournalEntryLine>();
        if (creditNote.ReceivableCredit > 0)
            lines.Add(new JournalEntryLine(tenantId, byCode["1100"].Id, byCode["1100"].Code, byCode["1100"].Name, 0, creditNote.ReceivableCredit, $"Nota de crédito · {sale.CustomerName}", costCenter?.CostCenterId, costCenter?.CostCenterCode, costCenter?.CostCenterName));
        if (creditNote.RefundAmount > 0 && creditNote.LedgerAccountId is { } ledgerId)
        {
            var account = byId[ledgerId];
            lines.Add(new JournalEntryLine(tenantId, account.Id, account.Code, account.Name, 0, creditNote.RefundAmount, $"Reembolso · {creditNote.PaymentMethodName}", costCenter?.CostCenterId, costCenter?.CostCenterCode, costCenter?.CostCenterName));
        }
        if (creditNote.Subtotal > 0)
            lines.Add(new JournalEntryLine(tenantId, byCode["4000"].Id, byCode["4000"].Code, byCode["4000"].Name, creditNote.Subtotal, 0, $"Devolución de venta · {sale.Number}", costCenter?.CostCenterId, costCenter?.CostCenterCode, costCenter?.CostCenterName));
        if (creditNote.TaxAmount > 0)
            lines.Add(new JournalEntryLine(tenantId, byCode["2100"].Id, byCode["2100"].Code, byCode["2100"].Name, creditNote.TaxAmount, 0, $"Impuesto reversado · {sale.Number}", costCenter?.CostCenterId, costCenter?.CostCenterCode, costCenter?.CostCenterName));
        var cost = creditNote.Lines.Sum(x => x.CostTotal);
        if (cost > 0)
        {
            if (cost > damagedCost)
                lines.Add(new JournalEntryLine(tenantId, byCode["1200"].Id, byCode["1200"].Code, byCode["1200"].Name, cost - damagedCost, 0, $"Inventario reintegrado · {sale.Number}", costCenter?.CostCenterId, costCenter?.CostCenterCode, costCenter?.CostCenterName));
            if (damagedCost > 0)
                lines.Add(new JournalEntryLine(tenantId, byCode["6000"].Id, byCode["6000"].Code, byCode["6000"].Name, damagedCost, 0, $"Pérdida por devolución dañada · {sale.Number}", costCenter?.CostCenterId, costCenter?.CostCenterCode, costCenter?.CostCenterName));
            lines.Add(new JournalEntryLine(tenantId, byCode["5000"].Id, byCode["5000"].Code, byCode["5000"].Name, 0, cost, $"Reverso de costo · {sale.Number}", costCenter?.CostCenterId, costCenter?.CostCenterCode, costCenter?.CostCenterName));
        }
        var entryDate = DateOnly.FromDateTime(businessClock.ToBusinessTime(creditNote.CreatedAtUtc).DateTime);
        var number = $"AUTO-{entryDate:yyyyMMdd}-{creditNote.Id:N}"[..36];
        db.JournalEntries.Add(new JournalEntry(tenantId, number, entryDate, $"Nota de crédito {creditNote.Number}", actorId,
            lines, "SALERETURN", creditNote.Id));
    }

    private static void EnsureSameSaleReturn(SaleReturn existing, Guid saleId, CreateSaleReturnRequest request)
    {
        var normalized = request.Lines.OrderBy(x => x.SaleLineId).ToArray();
        var previous = existing.Lines.OrderBy(x => x.SaleLineId).ToArray();
        if (existing.SaleId != saleId || (existing.RefundAmount > 0 && existing.PaymentMethodId != request.RefundPaymentMethodId) || previous.Length != normalized.Length ||
            previous.Where((line, index) => line.SaleLineId != normalized[index].SaleLineId || line.Quantity != normalized[index].Quantity || line.IsDamaged != normalized[index].IsDamaged).Any())
            throw new DomainException("La clave de idempotencia ya pertenece a otra devolución.");
    }
}
