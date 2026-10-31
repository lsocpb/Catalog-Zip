using System.Security.Cryptography;
using System.Text;

namespace CatalogZip.Core.Planning;

internal static class ProductFolders
{
    private const int MaximumLength = 80;

    public static Dictionary<string, string> Create(IReadOnlyList<Product> products)
    {
        var names = products.Select(product => new FolderName(product.Id, Slug(product.Handle),
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(product.Handle))))).ToArray();
        while (true)
        {
            var collisions = names.GroupBy(name => name.Value, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1).ToArray();
            if (collisions.Length == 0)
            {
                return names.ToDictionary(name => name.ProductId, name => name.Value, StringComparer.Ordinal);
            }

            foreach (var name in collisions.SelectMany(group => group))
            {
                if (name.SuffixLength == 64)
                {
                    throw new InvalidOperationException("Cannot resolve product folder hash collision.");
                }

                name.SuffixLength = name.SuffixLength == 0 ? 8 : Math.Min(64, name.SuffixLength + 2);
            }
        }
    }

    private static string Slug(string handle)
    {
        var slug = new StringBuilder();
        foreach (var character in handle)
        {
            if (char.IsAsciiLetterOrDigit(character) || character is '-' or '_')
            {
                slug.Append(character);
            }
            else if (slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        var value = slug.ToString().Trim('-', '_');
        if (value.Length == 0)
        {
            value = "product";
        }

        if (IsReserved(value))
        {
            value = "product-" + value;
        }

        return value[..Math.Min(value.Length, MaximumLength)];
    }

    private static bool IsReserved(string value) => value.Equals("CON", StringComparison.OrdinalIgnoreCase)
        || value.Equals("PRN", StringComparison.OrdinalIgnoreCase)
        || value.Equals("AUX", StringComparison.OrdinalIgnoreCase)
        || value.Equals("NUL", StringComparison.OrdinalIgnoreCase)
        || (value.Length == 4 && value[3] is >= '1' and <= '9'
            && (value.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || value.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)));

    private sealed class FolderName(string productId, string basis, string hash)
    {
        public string ProductId { get; } = productId;

        public int SuffixLength { get; set; }

        public string Value => SuffixLength == 0 ? basis
            : basis[..Math.Min(basis.Length, MaximumLength - SuffixLength - 1)] + "_" + hash[..SuffixLength];
    }
}
