using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.HumanResources;

public static class EvidencePdf
{
    public const int MaxBytes = 2 * 1024 * 1024;

    public static void Validate(ReadOnlySpan<byte> content)
    {
        if (content.Length > MaxBytes) throw new DomainException("El PDF supera 2 MB.");
        if (!content.StartsWith("%PDF-"u8) || !content.TrimEnd(" \t\r\n"u8).EndsWith("%%EOF"u8))
            throw new DomainException("El archivo no contiene un PDF completo.");
    }
}
