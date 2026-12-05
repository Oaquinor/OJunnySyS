using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tenancy;

public sealed class TenantPlan : Entity
{
    private TenantPlan() { }

    public TenantPlan(string code, string name, decimal monthlyPrice, string currencyCode, int? maxUsers = null, int? maxProducts = null)
    {
        Code = NormalizeCode(code);
        Update(name, monthlyPrice, currencyCode, true, maxUsers, maxProducts);
    }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public decimal MonthlyPrice { get; private set; }
    public string CurrencyCode { get; private set; } = "DOP";
    public bool IsAvailable { get; private set; }
    public int? MaxUsers { get; private set; }
    public int? MaxProducts { get; private set; }

    public void Update(string name, decimal monthlyPrice, string currencyCode, bool isAvailable) =>
        Update(name, monthlyPrice, currencyCode, isAvailable, MaxUsers, MaxProducts);

    public void Update(string name, decimal monthlyPrice, string currencyCode, bool isAvailable, int? maxUsers, int? maxProducts)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 80)
            throw new DomainException("El nombre del plan es obligatorio y no puede superar 80 caracteres.");
        if (monthlyPrice is < 0 or > 999999999.99m || decimal.Round(monthlyPrice, 2) != monthlyPrice)
            throw new DomainException("El precio mensual no puede ser negativo y debe tener hasta dos decimales.");
        if (string.IsNullOrWhiteSpace(currencyCode) || !System.Text.RegularExpressions.Regex.IsMatch(currencyCode.Trim(), "^[A-Za-z]{3}$"))
            throw new DomainException("La moneda del plan debe usar un código ISO de tres letras.");
        if (maxUsers is < 1 or > 1000000 || maxProducts is < 1 or > 10000000)
            throw new DomainException("Los límites deben ser números enteros positivos; déjalos vacíos si no hay límite.");
        Name = name.Trim();
        MonthlyPrice = monthlyPrice;
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
        IsAvailable = isAvailable;
        MaxUsers = maxUsers;
        MaxProducts = maxProducts;
        MarkUpdated();
    }

    private static string NormalizeCode(string code)
    {
        var normalized = code?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 40 ||
            !System.Text.RegularExpressions.Regex.IsMatch(normalized, "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
            throw new DomainException("El código del plan debe usar minúsculas, números y guiones simples.");
        return normalized;
    }
}
