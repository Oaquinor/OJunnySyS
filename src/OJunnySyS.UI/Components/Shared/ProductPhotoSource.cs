using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace OJunnySyS.UI.Components.Shared;

/// <summary>Display only protected uploads and well-formed HTTPS catalog links.</summary>
public static class ProductPhotoSource
{
    public static bool IsAllowed([NotNullWhen(true)] string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;

        // Keep this relative path in sync with ProductImageStorage.TryResolve.
        if (value.StartsWith('/'))
            return Regex.IsMatch(value, @"\A/media/products/[a-fA-F0-9]{32}\.(?:jpg|png|webp)\z",
                RegexOptions.CultureInvariant);

        return value.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            && !value.Contains('\\')
            && !value.Any(char.IsControl)
            && Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.IsWellFormedOriginalString()
            && uri.Host.Length > 0
            && uri.UserInfo.Length == 0;
    }
}
