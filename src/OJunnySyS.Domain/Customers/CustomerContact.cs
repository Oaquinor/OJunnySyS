using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Customers;

public sealed class CustomerContact : TenantEntity
{
    private CustomerContact() { }

    public CustomerContact(Guid tenantId, Guid customerId, string name, string? role, string? email, string? phone, bool isPrimary)
        : base(tenantId)
    {
        CustomerId = customerId;
        IsActive = true;
        Update(name, role, email, phone, isPrimary);
    }

    public Guid CustomerId { get; private set; }
    public string Name { get; private set; } = "";
    public string? Role { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public bool IsPrimary { get; private set; }
    public bool IsActive { get; private set; }
    public long Revision { get; private set; }

    public void Update(string name, string? role, string? email, string? phone, bool isPrimary)
    {
        name = name?.Trim() ?? "";
        role = Normalize(role); email = Normalize(email)?.ToLowerInvariant(); phone = Normalize(phone);
        if (name.Length is 0 or > 120) throw new DomainException("El nombre del contacto es obligatorio y admite hasta 120 caracteres.");
        if (role?.Length > 100 || email?.Length > 254 || phone?.Length > 40) throw new DomainException("Uno o más campos del contacto exceden el largo permitido.");
        if (email is not null && (!email.Contains('@', StringComparison.Ordinal) || email.StartsWith('@') || email.EndsWith('@')))
            throw new DomainException("El correo del contacto no es válido.");
        if (isPrimary && !IsActive) throw new DomainException("Activa el contacto antes de marcarlo como principal.");
        Name = name; Role = role; Email = email; Phone = phone; IsPrimary = isPrimary;
        Revision++; MarkUpdated();
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false; IsPrimary = false; Revision++; MarkUpdated();
    }

    public void SetPrimary(bool value)
    {
        if (value && !IsActive) throw new DomainException("Activa el contacto antes de marcarlo como principal.");
        if (IsPrimary == value) return;
        IsPrimary = value; Revision++; MarkUpdated();
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
