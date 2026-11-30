using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Customers;

public sealed class Customer : TenantEntity
{
    private Customer() { }

    public Customer(Guid tenantId, string firstName, string lastName, string email, string phone, string? company = null,
        string? taxIdentifier = null, string? billingAddress = null, string? city = null, string? province = null,
        string? postalCode = null, string? notes = null) : base(tenantId)
    {
        UpdateContact(firstName, lastName, email, phone, company, taxIdentifier, billingAddress, city, province, postalCode, notes);
        IsActive = true;
    }

    public string FirstName { get; private set; } = "";
    public string LastName { get; private set; } = "";
    public string FullName => $"{FirstName} {LastName}".Trim();
    public string Email { get; private set; } = "";
    public string Phone { get; private set; } = "";
    public string? Company { get; private set; }
    public string? TaxIdentifier { get; private set; }
    public string? BillingAddress { get; private set; }
    public string? City { get; private set; }
    public string? Province { get; private set; }
    public string? PostalCode { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; }
    public decimal LifetimeValue { get; private set; }
    public long Revision { get; private set; }

    public void UpdateContact(string firstName, string lastName, string email, string phone, string? company,
        string? taxIdentifier = null, string? billingAddress = null, string? city = null, string? province = null,
        string? postalCode = null, string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(firstName)) throw new DomainException("El nombre del cliente es obligatorio.");
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@', StringComparison.Ordinal)) throw new DomainException("El correo del cliente no es válido.");
        if (firstName.Trim().Length > 100 || lastName.Trim().Length > 100 || email.Trim().Length > 254 || phone.Trim().Length > 40 || company?.Trim().Length > 160
            || taxIdentifier?.Trim().Length > 30 || billingAddress?.Trim().Length > 240 || city?.Trim().Length > 100
            || province?.Trim().Length > 100 || postalCode?.Trim().Length > 20 || notes?.Trim().Length > 1000)
            throw new DomainException("Uno o más campos exceden el largo permitido.");
        FirstName = firstName.Trim(); LastName = lastName.Trim(); Email = email.Trim().ToLowerInvariant();
        Phone = phone.Trim(); Company = Normalize(company);
        TaxIdentifier = Normalize(taxIdentifier)?.ToUpperInvariant();
        BillingAddress = Normalize(billingAddress); City = Normalize(city); Province = Normalize(province);
        PostalCode = Normalize(postalCode); Notes = Normalize(notes);
        MarkChanged();
    }

    public void Deactivate() { if (!IsActive) return; IsActive = false; MarkChanged(); }
    public void RecordPurchase(decimal amount) { if (amount <= 0) throw new DomainException("El importe debe ser mayor que cero."); LifetimeValue += amount; MarkChanged(); }

    private void MarkChanged() { Revision++; MarkUpdated(); }
    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
