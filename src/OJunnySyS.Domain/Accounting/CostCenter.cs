using System.Text.RegularExpressions;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Accounting;

/// <summary>A tenant-owned accounting dimension used to report operational units.</summary>
public sealed class CostCenter : TenantEntity
{
    private CostCenter() { }

    public CostCenter(Guid tenantId, string code, string name, string? description = null) : base(tenantId)
    {
        Code = NormalizeCode(code);
        Name = NormalizeName(name);
        Description = NormalizeDescription(description);
        IsActive = true;
    }

    public string Code { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }
    public long Revision { get; private set; }

    public void Update(string name, string? description, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        Name = NormalizeName(name);
        Description = NormalizeDescription(description);
        Revision = checked(Revision + 1);
        MarkUpdated();
    }

    public void SetActive(bool active, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (IsActive == active) return;
        IsActive = active;
        Revision = checked(Revision + 1);
        MarkUpdated();
    }

    private void EnsureRevision(long expected) { if (Revision != expected) throw new ConcurrencyConflictException("El centro de costo cambió en otra sesión. Recarga antes de guardar."); }
    private static string NormalizeCode(string? code)
    {
        var value = code?.Trim().ToUpperInvariant() ?? "";
        if (value.Length is < 2 or > 24 || !Regex.IsMatch(value, "^[A-Z0-9][A-Z0-9_-]*$"))
            throw new DomainException("El código del centro de costo debe tener de 2 a 24 letras, números, guiones o guiones bajos.");
        return value;
    }
    private static string NormalizeName(string? name)
    {
        var value = name?.Trim() ?? "";
        if (value.Length is < 2 or > 120) throw new DomainException("El nombre del centro de costo debe tener entre 2 y 120 caracteres.");
        return value;
    }
    private static string? NormalizeDescription(string? description)
    {
        var value = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (value?.Length > 240) throw new DomainException("La descripción del centro de costo no puede superar 240 caracteres.");
        return value;
    }
}
