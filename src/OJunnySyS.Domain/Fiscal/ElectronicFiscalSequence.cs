using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Fiscal;

public sealed class ElectronicFiscalSequence : TenantEntity
{
    private static readonly HashSet<string> SupportedTypes = ["31", "32", "33", "34", "41", "43", "44", "45", "46", "47"];
    private ElectronicFiscalSequence() { }

    public ElectronicFiscalSequence(Guid tenantId, string documentType, long firstNumber, long lastNumber,
        DateOnly validThrough) : base(tenantId)
    {
        DocumentType = NormalizeType(documentType);
        if (firstNumber is < 1 or > 9_999_999_999 || lastNumber < firstNumber || lastNumber > 9_999_999_999)
            throw new DomainException("El rango e-NCF debe estar entre 0000000001 y 9999999999.");
        if (validThrough < DateOnly.FromDateTime(DateTime.UtcNow)) throw new DomainException("La vigencia del rango e-NCF no puede estar vencida.");
        FirstNumber = firstNumber;
        LastNumber = lastNumber;
        NextNumber = firstNumber;
        ValidThrough = validThrough;
        IsActive = true;
    }

    public string DocumentType { get; private set; } = "31";
    public long FirstNumber { get; private set; }
    public long LastNumber { get; private set; }
    public long NextNumber { get; private set; }
    public DateOnly ValidThrough { get; private set; }
    public bool IsActive { get; private set; }
    public long Revision { get; private set; }
    public bool IsExhausted => NextNumber > LastNumber;
    public long Remaining => Math.Max(0, LastNumber - NextNumber + 1);

    public string Issue(DateOnly issuedOn)
    {
        if (!IsActive) throw new DomainException("El rango e-NCF está inactivo.");
        if (issuedOn > ValidThrough) throw new DomainException($"El rango E{DocumentType} venció el {ValidThrough:dd/MM/yyyy}.");
        if (IsExhausted) throw new DomainException($"El rango E{DocumentType} se agotó. Registra otra autorización emitida por la DGII.");
        var eNcf = $"E{DocumentType}{NextNumber:0000000000}";
        NextNumber++;
        Revision++;
        MarkUpdated();
        return eNcf;
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        Revision++;
        MarkUpdated();
    }

    private static string NormalizeType(string documentType)
    {
        var normalized = documentType?.Trim();
        if (normalized is null || !SupportedTypes.Contains(normalized))
            throw new DomainException("El tipo de e-CF no está admitido para rangos electrónicos.");
        return normalized;
    }
}
