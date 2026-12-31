using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Presentation;

public sealed record ReceiptVisibility(bool Customer, bool Sku, bool Tax, bool UnitPrice, bool LineTotals)
{
    public static ReceiptVisibility For(SaleReceiptDto sale, TenantBusinessSettingsDto? settings)
    {
        var layout = sale.BranchPrintDetails?.Layout;
        return new(
            settings?.ReceiptShowCustomer == true && layout?.ShowCustomer != false,
            layout?.ShowSku ?? settings?.ReceiptShowSku ?? false,
            layout?.ShowTax ?? settings?.ReceiptShowTax ?? false,
            layout?.ShowUnitPrice ?? settings?.ReceiptShowUnitPrice ?? false,
            layout?.ShowLineTotals ?? settings?.ReceiptShowLineTotals ?? false);
    }
}
