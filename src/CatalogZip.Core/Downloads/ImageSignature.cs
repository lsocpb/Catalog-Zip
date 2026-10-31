namespace CatalogZip.Core.Downloads;

internal static class ImageSignature
{
    internal static bool IsSupportedMediaType(string? type) => type is not null &&
        (type.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase) || type.Equals("image/png", StringComparison.OrdinalIgnoreCase)
            || type.Equals("image/webp", StringComparison.OrdinalIgnoreCase));

    internal static string? GetExtension(ReadOnlySpan<byte> header, string? mediaType)
    {
        if (mediaType is null)
        {
            return null;
        }

        if (mediaType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
            && header.Length >= 20 && header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff && header[3] is >= 0xc0 and <= 0xfe)
        {
            return ".jpg";
        }

        if (mediaType.Equals("image/png", StringComparison.OrdinalIgnoreCase)
            && header.Length >= 24 && header.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            return ".png";
        }

        if (mediaType.Equals("image/webp", StringComparison.OrdinalIgnoreCase)
            && header.Length >= 20 && header[..4].SequenceEqual("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8)
            && (header.Slice(12, 4).SequenceEqual("VP8 "u8) || header.Slice(12, 4).SequenceEqual("VP8L"u8) || header.Slice(12, 4).SequenceEqual("VP8X"u8)))
        {
            return ".webp";
        }

        return null;
    }
}
