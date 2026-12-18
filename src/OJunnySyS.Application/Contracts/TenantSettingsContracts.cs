namespace OJunnySyS.Application.Contracts;

public sealed record UpdateReceiptQuickSettingsRequest(int PaperWidthMm, string Design, string Header, string Footer, int? MarginLeftMm = null, int? MarginRightMm = null);

public sealed record ElectronicFiscalLocationOption(string Code, string Name);

public sealed record TenantBusinessSettingsDto(string Name, string Slug, string TimeZoneId, string CurrencyCode, decimal DefaultTaxRate,
    string LegalName, string TaxIdentifier, string BusinessPhone, string BusinessAddress, string BusinessMunicipality,
    string BusinessProvince, string ReceiptHeader, string ReceiptFooter,
    int ReceiptPaperWidthMm, bool ReceiptShowCustomer, bool ReceiptShowSku, bool ReceiptShowTax, string ReceiptDesign,
    bool ReceiptCompactLineSpacing, string ReceiptFontFamily, int ReceiptFontSize, int ReceiptMarginLeftMm,
    int ReceiptMarginRightMm, bool ReceiptShowUnitPrice, bool ReceiptShowLineTotals);
public sealed record UpdateTenantBusinessSettingsRequest(string TimeZoneId, string CurrencyCode, decimal DefaultTaxRate,
    string LegalName, string TaxIdentifier, string BusinessPhone, string BusinessAddress, string BusinessMunicipality,
    string BusinessProvince, string ReceiptHeader, string ReceiptFooter,
    int ReceiptPaperWidthMm, bool ReceiptShowCustomer, bool ReceiptShowSku, bool ReceiptShowTax, string ReceiptDesign,
    bool ReceiptCompactLineSpacing, string ReceiptFontFamily, int ReceiptFontSize, int ReceiptMarginLeftMm,
    int ReceiptMarginRightMm, bool ReceiptShowUnitPrice, bool ReceiptShowLineTotals);
