using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Infrastructure.Persistence;

internal static class PaymentDestinationResolver
{
    public static async Task<(Guid LedgerId, Guid? BankId, string? BankName)> ResolveAsync(StoreDbContext db,
        Guid tenantId, Guid registerId, TenantPaymentMethod method, CancellationToken ct)
    {
        var tenantCurrency = await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.CurrencyCode).SingleAsync(ct);
        var isConfigured = await db.PosRegisterPaymentDestinations.AnyAsync(x => x.RegisterId == registerId && x.PaymentMethodId == method.Id, ct);
        var destination = await (from mapping in db.PosRegisterPaymentDestinations.AsNoTracking()
                                 join bank in db.BankAccounts.AsNoTracking() on new { mapping.TenantId, mapping.BankAccountId } equals new { bank.TenantId, BankAccountId = bank.Id }
                                 join ledger in db.ChartAccounts.AsNoTracking() on new { bank.TenantId, Id = bank.LedgerAccountId } equals new { ledger.TenantId, ledger.Id }
                                 where mapping.RegisterId == registerId && mapping.PaymentMethodId == method.Id && bank.IsActive &&
                                       bank.CurrencyCode == tenantCurrency &&
                                       ledger.IsActive && ledger.Type == AccountType.Asset && ledger.Code.StartsWith("10")
                                 select new { bank.Id, bank.Name, bank.LedgerAccountId }).SingleOrDefaultAsync(ct);
        if (destination is not null) return (destination.LedgerAccountId, destination.Id, destination.Name);
        if (isConfigured) throw new DomainException("La cuenta bancaria asignada al terminal está inactiva o ya no es válida. Revisa la configuración del POS.");
        if (method.LedgerAccountId is not { } ledgerId || !await db.ChartAccounts.AnyAsync(x => x.Id == ledgerId && x.IsActive && x.Type == AccountType.Asset && x.Code.StartsWith("10"), ct))
            throw new DomainException("Configura una cuenta contable activa para este medio de pago o asígnale una cuenta bancaria en el terminal.");
        return (ledgerId, null, null);
    }
}
