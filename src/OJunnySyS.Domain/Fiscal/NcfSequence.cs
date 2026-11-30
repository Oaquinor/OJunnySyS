using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Fiscal;

/// <summary>A DGII-authorized paper NCF range. Electronic e-CF folios follow a separate signing and transmission workflow.</summary>
public sealed class NcfSequence : TenantEntity
{
    private static readonly HashSet<string> SupportedTypes = ["B01", "B02", "B03", "B04", "B11", "B12", "B13", "B14", "B15", "B16", "B17"];
    private NcfSequence() { }

    public NcfSequence(Guid tenantId, string type, long firstNumber, long lastNumber, DateOnly validThrough) : base(tenantId)
    {
        Type = NormalizeType(type);
        if (firstNumber is < 1 or > 99_999_999 || lastNumber < firstNumber || lastNumber > 99_999_999)
            throw new DomainException("El rango autorizado debe estar entre 00000001 y 99999999 y tener un final mayor o igual al inicio.");
        if (validThrough < DateOnly.FromDateTime(DateTime.UtcNow)) throw new DomainException("La vigencia de la secuencia no puede estar vencida.");
        FirstNumber = firstNumber;
        LastNumber = lastNumber;
        NextNumber = firstNumber;
        ValidThrough = validThrough;
        IsActive = true;
    }

    public string Type { get; private set; } = "B02";
    public long FirstNumber { get; private set; }
    public long LastNumber { get; private set; }
    public long NextNumber { get; private set; }
    public DateOnly ValidThrough { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsExhausted => NextNumber > LastNumber;
    public long Remaining => Math.Max(0, LastNumber - NextNumber + 1);

    public string Issue(DateOnly issuedOn)
    {
        if (!IsActive) throw new DomainException("La secuencia fiscal está inactiva.");
        if (issuedOn > ValidThrough) throw new DomainException($"La secuencia {Type} venció el {ValidThrough:dd/MM/yyyy}.");
        if (IsExhausted) throw new DomainException($"La secuencia autorizada {Type} se agotó. Registra un nuevo rango aprobado por la DGII.");
        var number = $"{Type}{NextNumber:00000000}";
        NextNumber++;
        MarkUpdated();
        return number;
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        MarkUpdated();
    }

    private static string NormalizeType(string type)
    {
        var normalized = type?.Trim().ToUpperInvariant();
        if (normalized is null || !SupportedTypes.Contains(normalized))
            throw new DomainException("El tipo de NCF en papel no está admitido. Las secuencias e-CF se administran por separado.");
        return normalized;
    }
}
