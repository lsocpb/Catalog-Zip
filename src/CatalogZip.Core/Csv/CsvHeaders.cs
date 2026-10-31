namespace CatalogZip.Core.Csv;

internal sealed class CsvHeaders
{
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Handle"] = "handle",
        ["URL handle"] = "handle",
        ["Title"] = "title",
        ["Variant SKU"] = "sku",
        ["SKU"] = "sku",
        ["Image Src"] = "image",
        ["Product image URL"] = "image",
        ["Image Position"] = "position",
        ["Variant Image"] = "variant",
        ["Variant image URL"] = "variant",
    };

    private readonly Dictionary<string, int> columns = new(StringComparer.Ordinal);

    public CsvHeaders(string[] header)
    {
        for (var index = 0; index < header.Length; index++)
        {
            var name = header[index].Trim();
            if (index == 0)
            {
                name = name.TrimStart('\uFEFF').Trim();
            }

            if (Aliases.TryGetValue(name, out var canonical) && !columns.TryAdd(canonical, index))
            {
                throw new CatalogueInputException("INVALID_CSV", $"Duplicate column for canonical field '{canonical}'.");
            }
        }

        if (!columns.ContainsKey("handle") || (!columns.ContainsKey("image") && !columns.ContainsKey("variant")))
        {
            throw new CatalogueInputException("INVALID_CSV", "CSV requires Handle (or URL handle) and an Image Src or Variant Image column (or supported alias).");
        }
    }

    public string? Read(string[] record, string field)
    {
        if (!columns.TryGetValue(field, out var index))
        {
            return null;
        }

        var value = record[index].Trim();
        return value.Length == 0 ? null : value;
    }
}
