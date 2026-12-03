using System.Security.Cryptography;

namespace OJunnySyS.Domain.Common;

public sealed record PrivateAttachmentFileMetadata(string FileName, string ContentType, int SizeBytes, string Sha256);

/// <summary>Shared allowlist, filename normalization, size, signature and digest rules for private evidence files.</summary>
public static class PrivateAttachmentFile
{
    public const int MaxFileBytes = 8 * 1024 * 1024;
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
        { "application/pdf", "image/jpeg", "image/png" };

    public static PrivateAttachmentFileMetadata Validate(string? fileName, string? contentType, byte[] content)
    {
        if (content is not { Length: > 0 and <= MaxFileBytes })
            throw new DomainException("El comprobante debe tener un tamaño máximo de 8 MB.");
        var safeName = Path.GetFileName(fileName?.Trim().Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(safeName) || safeName.Length > 180 || safeName.Any(char.IsControl))
            throw new DomainException("El nombre del comprobante no es válido.");
        if (string.IsNullOrWhiteSpace(contentType) || !AllowedTypes.Contains(contentType))
            throw new DomainException("Adjunta un comprobante PDF, JPEG o PNG.");
        var normalizedType = contentType.ToLowerInvariant();
        var extension = Path.GetExtension(safeName);
        var extensionMatches = normalizedType switch
        {
            "application/pdf" => extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase),
            "image/jpeg" => extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase),
            "image/png" => extension.Equals(".png", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
        if (!extensionMatches) throw new DomainException("La extensión del archivo no coincide con su tipo.");
        if (!MatchesSignature(content, normalizedType))
            throw new DomainException("El contenido del archivo no coincide con el tipo de comprobante seleccionado.");
        return new PrivateAttachmentFileMetadata(safeName, normalizedType, content.Length,
            Convert.ToHexString(SHA256.HashData(content)));
    }

    public static string ComputeSha256(byte[] content)
    {
        if (content is not { Length: > 0 and <= MaxFileBytes })
            throw new DomainException("El comprobante debe tener un tamaño máximo de 8 MB.");
        return Convert.ToHexString(SHA256.HashData(content));
    }

    private static bool MatchesSignature(ReadOnlySpan<byte> content, string contentType)
    {
        if (contentType == "application/pdf") return content.Length >= 5 && content[..5].SequenceEqual("%PDF-"u8);
        ReadOnlySpan<byte> png = [137, 80, 78, 71, 13, 10, 26, 10];
        if (contentType == "image/png") return content.Length >= png.Length && content[..png.Length].SequenceEqual(png);
        return contentType == "image/jpeg" && content.Length >= 3
            && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF;
    }
}
