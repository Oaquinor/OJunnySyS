using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Accounting;

/// <summary>A tenant-owned asset register. Depreciation is a management preview only.</summary>
public sealed class FixedAsset : TenantEntity
{
    private FixedAsset() { }

    public FixedAsset(Guid tenantId, string code, string name, string category, DateOnly acquiredOn,
        decimal acquisitionCost, decimal residualValue, int usefulLifeMonths, string location, string? sourceReference = null)
        : base(tenantId)
    {
        Code = NormalizeCode(code);
        Name = ValidateText(name, 120, "El nombre del activo es obligatorio.");
        Category = ValidateText(category, 60, "La categoría del activo es obligatoria.");
        AcquiredOn = ValidateDate(acquiredOn);
        AcquisitionCost = ValidateMoney(acquisitionCost, allowZero: false, "El costo de adquisición debe ser mayor que cero y tener hasta dos decimales.");
        ResidualValue = ValidateMoney(residualValue, allowZero: true, "El valor residual no puede ser negativo y debe tener hasta dos decimales.");
        if (ResidualValue > AcquisitionCost) throw new DomainException("El valor residual no puede superar el costo de adquisición.");
        UsefulLifeMonths = ValidateLife(usefulLifeMonths);
        FixedAssetDepreciationCalculator.ValidateScheduleRange(AcquiredOn, UsefulLifeMonths);
        Location = ValidateText(location, 120, "La ubicación es obligatoria.");
        SourceReference = ValidateOptionalText(sourceReference, 160);
    }

    public string Code { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string Category { get; private set; } = "";
    public DateOnly AcquiredOn { get; private set; }
    public decimal AcquisitionCost { get; private set; }
    public decimal ResidualValue { get; private set; }
    public int UsefulLifeMonths { get; private set; }
    public string Location { get; private set; } = "";
    /// <summary>Free-text evidence reference only; it is not a verified purchase link.</summary>
    public string? SourceReference { get; private set; }
    public bool IsActive { get; private set; } = true;
    public long Revision { get; private set; }

    public void Revise(string code, string name, string category, DateOnly acquiredOn, decimal acquisitionCost,
        decimal residualValue, int usefulLifeMonths, string location, string? sourceReference, long expectedRevision)
    {
        if (Revision != expectedRevision)
            throw new ConcurrencyConflictException("El activo cambió en otra sesión. Recarga antes de guardar.");

        var normalizedCode = NormalizeCode(code);
        var validatedName = ValidateText(name, 120, "El nombre del activo es obligatorio.");
        var validatedCategory = ValidateText(category, 60, "La categoría del activo es obligatoria.");
        var validatedDate = ValidateDate(acquiredOn);
        var validatedCost = ValidateMoney(acquisitionCost, allowZero: false, "El costo de adquisición debe ser mayor que cero y tener hasta dos decimales.");
        var validatedResidual = ValidateMoney(residualValue, allowZero: true, "El valor residual no puede ser negativo y debe tener hasta dos decimales.");
        if (validatedResidual > validatedCost) throw new DomainException("El valor residual no puede superar el costo de adquisición.");

        var validatedLife = ValidateLife(usefulLifeMonths);
        FixedAssetDepreciationCalculator.ValidateScheduleRange(validatedDate, validatedLife);
        var validatedLocation = ValidateText(location, 120, "La ubicación es obligatoria.");
        var validatedReference = ValidateOptionalText(sourceReference, 160);

        Code = normalizedCode;
        Name = validatedName;
        Category = validatedCategory;
        AcquiredOn = validatedDate;
        AcquisitionCost = validatedCost;
        ResidualValue = validatedResidual;
        UsefulLifeMonths = validatedLife;
        Location = validatedLocation;
        SourceReference = validatedReference;
        Revision = checked(Revision + 1);
        MarkUpdated();
    }

    public void SetActive(bool isActive, long expectedRevision)
    {
        if (Revision != expectedRevision)
            throw new ConcurrencyConflictException("El activo cambió en otra sesión. Recarga antes de guardar.");
        if (IsActive == isActive) return;
        IsActive = isActive;
        Revision = checked(Revision + 1);
        MarkUpdated();
    }

    /// <summary>
    /// Produces an indicative straight-line schedule, beginning in the acquisition month.
    /// It does not post journal entries or assert a tax/accounting policy.
    /// </summary>
    public IReadOnlyList<FixedAssetDepreciationPeriod> PreviewMonthlyDepreciation() =>
        FixedAssetDepreciationCalculator.Preview(AcquiredOn, AcquisitionCost, ResidualValue, UsefulLifeMonths);


    private static DateOnly ValidateDate(DateOnly value)
    {
        if (value == default) throw new DomainException("La fecha de adquisición es obligatoria.");
        return value;
    }

    private static int ValidateLife(int value)
    {
        if (value is < 1 or > 600) throw new DomainException("La vida útil estimada debe estar entre 1 y 600 meses.");
        return value;
    }

    private static decimal ValidateMoney(decimal value, bool allowZero, string message)
    {
        if ((!allowZero && value <= 0) || (allowZero && value < 0) || value > 999999999999.99m
            || value != decimal.Round(value, 2, MidpointRounding.AwayFromZero))
            throw new DomainException(message);
        return value;
    }

    private static string NormalizeCode(string? value)
    {
        var normalized = value?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 32)
            throw new DomainException("El código del activo es obligatorio y no puede superar 32 caracteres.");
        return normalized;
    }

    private static string ValidateText(string? value, int maxLength, string message)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text) || text.Length > maxLength) throw new DomainException(message);
        return text;
    }

    private static string? ValidateOptionalText(string? value, int maxLength)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length > maxLength) throw new DomainException($"La referencia documental no puede superar {maxLength} caracteres.");
        return text;
    }
}

public sealed record FixedAssetDepreciationPeriod(DateOnly PeriodStart, int Sequence, decimal DepreciationAmount, decimal ClosingBookValue);

public static class FixedAssetDepreciationCalculator
{
    public static IReadOnlyList<FixedAssetDepreciationPeriod> Preview(DateOnly acquiredOn, decimal cost, decimal residual, int usefulLifeMonths)
    {
        ValidateScheduleRange(acquiredOn, usefulLifeMonths);
        if (cost <= 0 || residual < 0 || residual > cost ||
            cost > 999999999999.99m || cost != decimal.Round(cost, 2) || residual != decimal.Round(residual, 2))
            throw new DomainException("Los datos del activo no permiten calcular una vista previa.");

        var baseAmount = cost - residual;
        var regularAmount = decimal.Round(baseAmount / usefulLifeMonths, 2, MidpointRounding.AwayFromZero);
        var remaining = baseAmount;
        var date = new DateOnly(acquiredOn.Year, acquiredOn.Month, 1);
        var result = new List<FixedAssetDepreciationPeriod>(usefulLifeMonths);

        for (var sequence = 1; sequence <= usefulLifeMonths; sequence++)
        {
            var amount = decimal.Round(sequence == usefulLifeMonths ? remaining : Math.Min(regularAmount, remaining), 2, MidpointRounding.AwayFromZero);
            remaining = decimal.Round(remaining - amount, 2, MidpointRounding.AwayFromZero);
            result.Add(new FixedAssetDepreciationPeriod(date, sequence, amount,
                decimal.Round(cost - (baseAmount - remaining), 2, MidpointRounding.AwayFromZero)));
            if (sequence < usefulLifeMonths) date = date.AddMonths(1);
        }

        return result;
    }

    internal static void ValidateScheduleRange(DateOnly date, int usefulLifeMonths)
    {
        if (date == default || usefulLifeMonths is < 1 or > 600 ||
            (9999 - date.Year) * 12 + (12 - date.Month) < usefulLifeMonths - 1)
            throw new DomainException("La fecha y vida útil deben permitir calcular todos los meses de depreciación.");
    }
}
