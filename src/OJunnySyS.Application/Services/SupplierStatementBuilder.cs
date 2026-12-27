using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Services;

/// <summary>Builds a supplier statement from persisted invoices and applied credits/payments.</summary>
public static class SupplierStatementBuilder
{
    public static SupplierStatementReport Build(Guid supplierId, string supplierName, DateOnly from, DateOnly to,
        SupplierStatementData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (supplierId == Guid.Empty || from > to) throw new ArgumentException("El proveedor y el período deben ser válidos.");
        var ordered = data.Movements.OrderBy(x => x.OccurredAtUtc).ThenBy(x => x.Id).ToArray();
        var balance = decimal.Round(data.OpeningBalance, 2, MidpointRounding.AwayFromZero);
        var entries = new SupplierStatementLine[ordered.Length];
        for (var index = 0; index < ordered.Length; index++)
        {
            var movement = ordered[index];
            balance = decimal.Round(balance + movement.Debit - movement.Credit, 2, MidpointRounding.AwayFromZero);
            entries[index] = new SupplierStatementLine(movement.Id, movement.OccurredAtUtc, movement.Reference,
                movement.Type, movement.Description, movement.Debit, movement.Credit, balance);
        }
        return new SupplierStatementReport(supplierId, supplierName, from, to,
            decimal.Round(data.OpeningBalance, 2, MidpointRounding.AwayFromZero),
            ordered.Where(x => x.Type == SupplierStatementEntryType.Invoice).Sum(x => x.Debit),
            ordered.Where(x => x.Type == SupplierStatementEntryType.Payment).Sum(x => x.Credit),
            ordered.Where(x => x.Type is SupplierStatementEntryType.CreditNote or SupplierStatementEntryType.CreditApplication or SupplierStatementEntryType.AdvanceApplication).Sum(x => x.Credit),
            balance, entries);
    }
}
