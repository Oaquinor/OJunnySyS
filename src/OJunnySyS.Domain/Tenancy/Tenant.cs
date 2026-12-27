using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tenancy;

public enum TenantStatus { Trial, Active, Suspended, Closed }

public sealed class Tenant : Entity
{
    private Tenant() { }

    public Tenant(string name, string slug, string ownerEmail, string timeZoneId, string currencyCode = "DOP")
    {
        UpdateProfile(name, slug, ownerEmail, timeZoneId, currencyCode);
        StartTrial(DateTimeOffset.UtcNow.AddDays(14));
    }

    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string OwnerEmail { get; private set; } = string.Empty;
    public string TimeZoneId { get; private set; } = "America/Santo_Domingo";
    public string CurrencyCode { get; private set; } = "DOP";
    public decimal DefaultTaxRate { get; private set; } = 0.18m;
    public string LegalName { get; private set; } = string.Empty;
    public string TaxIdentifier { get; private set; } = string.Empty;
    public string BusinessPhone { get; private set; } = string.Empty;
    public string BusinessAddress { get; private set; } = string.Empty;
    public string BusinessMunicipality { get; private set; } = string.Empty;
    public string BusinessProvince { get; private set; } = string.Empty;
    public string ReceiptHeader { get; private set; } = string.Empty;
    public string ReceiptFooter { get; private set; } = "Gracias por su compra.";
    public int ReceiptPaperWidthMm { get; private set; } = 80;
    public bool ReceiptShowCustomer { get; private set; } = true;
    public bool ReceiptShowSku { get; private set; } = true;
    public bool ReceiptShowTax { get; private set; } = true;
    public string ReceiptDesign { get; private set; } = "classic";
    public bool ReceiptCompactLineSpacing { get; private set; }
    public string ReceiptFontFamily { get; private set; } = "modern";
    public int ReceiptFontSize { get; private set; } = 12;
    public int ReceiptMarginLeftMm { get; private set; }
    public int ReceiptMarginRightMm { get; private set; }
    public bool ReceiptShowUnitPrice { get; private set; } = true;
    public bool ReceiptShowLineTotals { get; private set; } = true;
    public string PlanCode { get; private set; } = "trial";
    public TenantStatus Status { get; private set; }
    public DateTimeOffset? TrialEndsAtUtc { get; private set; }
    public DateTimeOffset? SubscriptionAccessUntilUtc { get; private set; }

    public void UpdateProfile(string name, string slug, string ownerEmail, string timeZoneId, string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 160) throw new DomainException("El nombre de la empresa es obligatorio y no puede superar 160 caracteres.");
        if (string.IsNullOrWhiteSpace(slug) || slug.Trim().Length > 80 || !System.Text.RegularExpressions.Regex.IsMatch(slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$")) throw new DomainException("El identificador web debe usar letras minúsculas, números y guiones.");
        if (string.IsNullOrWhiteSpace(ownerEmail) || ownerEmail.Trim().Length > 254 || !ownerEmail.Contains('@')) throw new DomainException("El correo del responsable no es válido.");
        if (string.IsNullOrWhiteSpace(timeZoneId) || timeZoneId.Length > 100) throw new DomainException("La zona horaria no es válida.");
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3) throw new DomainException("La moneda debe usar un código ISO de tres letras.");
        Name = name.Trim(); Slug = slug.Trim(); OwnerEmail = ownerEmail.Trim().ToLowerInvariant();
        TimeZoneId = timeZoneId.Trim(); CurrencyCode = currencyCode.Trim().ToUpperInvariant(); MarkUpdated();
    }

    public void Activate(string planCode)
    {
        if (Status == TenantStatus.Closed) throw new DomainException("Una empresa cerrada no se puede reactivar.");
        var normalizedPlanCode = planCode?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedPlanCode) || normalizedPlanCode.Length > 40 ||
            !System.Text.RegularExpressions.Regex.IsMatch(normalizedPlanCode, "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
            throw new DomainException("El código del plan debe usar minúsculas, números y guiones simples.");
        PlanCode = normalizedPlanCode; Status = TenantStatus.Active; TrialEndsAtUtc = null; SubscriptionAccessUntilUtc = null; MarkUpdated();
    }

    public void ActivateFromSubscription(string planCode, DateTimeOffset paidThroughUtc)
    {
        if (Status == TenantStatus.Closed) throw new DomainException("Una empresa cerrada no se puede reactivar.");
        if (Status == TenantStatus.Suspended) throw new DomainException("La empresa está suspendida por la administración y no se puede reactivar mediante un pago.");
        var normalizedPlanCode = planCode?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedPlanCode) || normalizedPlanCode.Length > 40 ||
            !System.Text.RegularExpressions.Regex.IsMatch(normalizedPlanCode, "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
            throw new DomainException("El código del plan debe usar minúsculas, números y guiones simples.");
        if (paidThroughUtc <= DateTimeOffset.UtcNow) throw new DomainException("El período pagado debe finalizar en el futuro.");
        PlanCode = normalizedPlanCode;
        Status = TenantStatus.Active;
        TrialEndsAtUtc = null;
        SubscriptionAccessUntilUtc = paidThroughUtc.ToUniversalTime().AddDays(7);
        MarkUpdated();
    }

    public void UpdateBusinessSettings(string timeZoneId, string currencyCode, decimal defaultTaxRate)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId) || timeZoneId.Length > 100) throw new DomainException("La zona horaria no es válida.");
        if (string.IsNullOrWhiteSpace(currencyCode) || !System.Text.RegularExpressions.Regex.IsMatch(currencyCode.Trim(), "^[A-Za-z]{3}$"))
            throw new DomainException("La moneda debe usar un código ISO de tres letras.");
        if (defaultTaxRate is < 0 or > 1) throw new DomainException("La tasa de impuesto debe estar entre 0 % y 100 %.");
        TimeZoneId = timeZoneId.Trim();
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
        DefaultTaxRate = decimal.Round(defaultTaxRate, 4);
        MarkUpdated();
    }

    public void UpdateReceiptSettings(string legalName, string taxIdentifier, string businessPhone, string businessAddress,
        string businessMunicipality, string businessProvince,
        string receiptHeader, string receiptFooter, int paperWidthMm, bool showCustomer, bool showSku, bool showTax,
        string design, bool compactLineSpacing, string fontFamily, int fontSize, int marginLeftMm, int marginRightMm,
        bool showUnitPrice, bool showLineTotals)
    {
        if (legalName?.Trim().Length > 160 || taxIdentifier?.Trim().Length > 40 || businessPhone?.Trim().Length > 40 ||
            businessAddress?.Trim().Length > 240 || businessMunicipality?.Trim().Length > 50 || businessProvince?.Trim().Length > 50 ||
            receiptHeader?.Trim().Length > 240 || receiptFooter?.Trim().Length > 240)
            throw new DomainException("Uno de los datos del recibo supera el máximo permitido.");
        if (string.IsNullOrWhiteSpace(businessMunicipality) != string.IsNullOrWhiteSpace(businessProvince) ||
            (!string.IsNullOrWhiteSpace(businessMunicipality) &&
             (!System.Text.RegularExpressions.Regex.IsMatch(businessMunicipality, "^\\d{6}$") ||
              !System.Text.RegularExpressions.Regex.IsMatch(businessProvince!, "^\\d{6}$"))))
            throw new DomainException("La provincia y el municipio deben ser códigos geográficos DGII de seis dígitos.");
        if (paperWidthMm is not (58 or 78 or 80 or 210)) throw new DomainException("Elige un ancho de papel de 58, 78, 80 o 210 mm.");
        if (design is not ("classic" or "minimal" or "detailed")) throw new DomainException("El diseño del recibo no es válido.");
        if (fontFamily is not ("classic" or "modern" or "compact")) throw new DomainException("La tipografía del recibo no es válida.");
        if (fontSize is not (11 or 12 or 13)) throw new DomainException("El tamaño de letra debe ser pequeño, mediano o grande.");
        if (marginLeftMm is < 0 or > 10 || marginRightMm is < 0 or > 10) throw new DomainException("Los márgenes del recibo deben estar entre 0 y 10 mm.");
        LegalName = legalName?.Trim() ?? string.Empty; TaxIdentifier = taxIdentifier?.Trim() ?? string.Empty;
        BusinessPhone = businessPhone?.Trim() ?? string.Empty; BusinessAddress = businessAddress?.Trim() ?? string.Empty;
        BusinessMunicipality = businessMunicipality?.Trim() ?? string.Empty; BusinessProvince = businessProvince?.Trim() ?? string.Empty;
        ReceiptHeader = receiptHeader?.Trim() ?? string.Empty; ReceiptFooter = receiptFooter?.Trim() ?? string.Empty;
        ReceiptPaperWidthMm = paperWidthMm; ReceiptShowCustomer = showCustomer; ReceiptShowSku = showSku; ReceiptShowTax = showTax;
        ReceiptDesign = design; ReceiptCompactLineSpacing = compactLineSpacing; ReceiptFontFamily = fontFamily;
        ReceiptFontSize = fontSize; ReceiptMarginLeftMm = marginLeftMm; ReceiptMarginRightMm = marginRightMm;
        ReceiptShowUnitPrice = showUnitPrice; ReceiptShowLineTotals = showLineTotals;
        MarkUpdated();
    }

    public void Suspend() { if (Status == TenantStatus.Closed) throw new DomainException("La empresa ya está cerrada."); Status = TenantStatus.Suspended; MarkUpdated(); }
    public void Close() { Status = TenantStatus.Closed; MarkUpdated(); }
    public void StartTrial(DateTimeOffset endsAtUtc) { if (endsAtUtc <= DateTimeOffset.UtcNow) throw new DomainException("La fecha de fin de prueba debe estar en el futuro."); TrialEndsAtUtc = endsAtUtc.ToUniversalTime(); Status = TenantStatus.Trial; PlanCode = "trial"; MarkUpdated(); }

    public void EnsureCanOperate(DateTimeOffset nowUtc)
    {
        if (Status == TenantStatus.Suspended) throw new TenantAccessException("El acceso de esta empresa está suspendido. Contacta a la administración de OjunnySyS.");
        if (Status == TenantStatus.Closed) throw new TenantAccessException("Este espacio de empresa está cerrado.");
        if (Status == TenantStatus.Active && SubscriptionAccessUntilUtc is { } paidThrough && paidThrough <= nowUtc)
            throw new TenantAccessException("El período pagado de esta suscripción terminó. Revisa Plan y facturas para renovarla.", requiresSubscriptionRenewal: true);
        if (Status == TenantStatus.Trial && TrialEndsAtUtc is { } end && end <= nowUtc)
            throw new TenantAccessException("El período de prueba de esta empresa terminó. Contacta a la administración para elegir un plan.");
    }
}

public sealed class TenantAccessException(string message, bool requiresSubscriptionRenewal = false) : Exception(message)
{
    public bool RequiresSubscriptionRenewal { get; } = requiresSubscriptionRenewal;
}
