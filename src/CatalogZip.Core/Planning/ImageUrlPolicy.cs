namespace CatalogZip.Core.Planning;

public static class ImageUrlPolicy
{
    public static string? GetErrorCode(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        // Uri repairs some malformed input. Reject these forms explicitly;
        // retain the original URL, including query order, as its identity.
        for (var index = 0; index < url.Length; index++)
        {
            if (char.IsWhiteSpace(url[index]) || char.IsControl(url[index]) || url[index] == '\\'
                || (url[index] == '%' && (index + 2 >= url.Length || !Uri.IsHexDigit(url[index + 1]) || !Uri.IsHexDigit(url[index + 2]))))
            {
                return "INVALID_IMAGE_URL";
            }
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
        {
            return "INVALID_IMAGE_URL";
        }

        var authorityStart = url.IndexOf("://", StringComparison.Ordinal);
        var authorityEnd = authorityStart < 0 ? -1 : url.IndexOfAny(['/', '?', '#'], authorityStart + 3);
        var authority = authorityStart < 0 ? string.Empty : url[(authorityStart + 3)..(authorityEnd < 0 ? url.Length : authorityEnd)];
        if (uri.Scheme != Uri.UriSchemeHttps || uri.Port != 443
            || !string.Equals(uri.Host, "cdn.shopify.com", StringComparison.OrdinalIgnoreCase)
            || uri.UserInfo.Length != 0 || authority.Contains('@', StringComparison.Ordinal) || url.Contains('#', StringComparison.Ordinal))
        {
            return "UNSUPPORTED_SOURCE";
        }

        return null;
    }
}
