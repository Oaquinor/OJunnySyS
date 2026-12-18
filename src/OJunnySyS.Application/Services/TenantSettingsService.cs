using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class TenantSettingsService(ITenantSettingsRepository repository, IElectronicFiscalLocationCatalog fiscalLocations)
{
    public Task<TenantBusinessSettingsDto> GetAsync(CancellationToken cancellationToken = default) => repository.GetAsync(cancellationToken);

    public async Task<TenantBusinessSettingsDto> UpdateReceiptQuickSettingsAsync(UpdateReceiptQuickSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var current = await GetAsync(cancellationToken);
        return await UpdateAsync(new UpdateTenantBusinessSettingsRequest(current.TimeZoneId, current.CurrencyCode,
            current.DefaultTaxRate, current.LegalName, current.TaxIdentifier, current.BusinessPhone, current.BusinessAddress,
            current.BusinessMunicipality, current.BusinessProvince, request.Header, request.Footer, request.PaperWidthMm,
            current.ReceiptShowCustomer, current.ReceiptShowSku, current.ReceiptShowTax, request.Design,
            current.ReceiptCompactLineSpacing, current.ReceiptFontFamily, current.ReceiptFontSize, request.MarginLeftMm ?? current.ReceiptMarginLeftMm,
            request.MarginRightMm ?? current.ReceiptMarginRightMm, current.ReceiptShowUnitPrice, current.ReceiptShowLineTotals), cancellationToken);
    }

    public Task<TenantBusinessSettingsDto> UpdateAsync(UpdateTenantBusinessSettingsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var hasProvince = !string.IsNullOrWhiteSpace(request.BusinessProvince);
        var hasMunicipality = !string.IsNullOrWhiteSpace(request.BusinessMunicipality);
        if (hasProvince != hasMunicipality || (hasProvince && !fiscalLocations.IsValid(request.BusinessProvince, request.BusinessMunicipality)))
            throw new DomainException("Selecciona una provincia y su municipio de la lista oficial DGII.");
        return repository.UpdateAsync(request with
        {
            TimeZoneId = request.TimeZoneId?.Trim() ?? string.Empty,
            CurrencyCode = request.CurrencyCode?.Trim().ToUpperInvariant() ?? string.Empty
        }, cancellationToken);
    }
}
