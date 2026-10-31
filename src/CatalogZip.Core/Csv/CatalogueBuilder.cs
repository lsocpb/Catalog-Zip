using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CatalogZip.Core.Csv;

internal static class CatalogueBuilder
{
    public static Catalogue Build(int parsedRecords, List<CsvProductRow> rows)
    {
        var diagnostics = new List<Diagnostic>();
        foreach (var row in rows.Where(row => row.Handle is null))
        {
            diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, "MISSING_HANDLE", "Nonempty record skipped because the product handle is missing.", SourceRecord: row.SourceRecord));
        }

        var products = rows.Where(row => row.Handle is not null).GroupBy(row => row.Handle!, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => BuildProduct(group, diagnostics)).ToArray();
        return new Catalogue(parsedRecords, products, diagnostics.OrderBy(diagnostic => diagnostic.SourceRecord).ThenBy(diagnostic => diagnostic.Code, StringComparer.Ordinal).ToArray());
    }

    private static Product BuildProduct(IGrouping<string, CsvProductRow> group, List<Diagnostic> diagnostics)
    {
        var productId = "p_" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(group.Key)));
        var title = group.FirstOrDefault(row => row.Title is not null)?.Title;
        var gallery = new Dictionary<string, GalleryImage>(StringComparer.Ordinal);
        var variants = new List<VariantImageAssociation>();
        foreach (var row in group)
        {
            if (row.Title is not null && row.Title != title)
            {
                diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, "CONFLICTING_TITLE", "Conflicting title; the first nonempty title is retained.", productId, row.SourceRecord));
            }

            AddGalleryImage(row, productId, gallery, diagnostics);
            if (row.VariantImageUrl is not null)
            {
                variants.Add(new VariantImageAssociation(row.VariantImageUrl, row.SourceRecord, row.Sku));
            }
        }

        var orderedGallery = gallery.Values.OrderBy(image => image.Position is null).ThenBy(image => image.Position).ThenBy(image => image.SourceRecord).ToArray();
        var product = new Product(productId, group.Key, title,
            group.Where(row => row.Sku is not null).Select(row => row.Sku!).Distinct(StringComparer.Ordinal).ToArray(), orderedGallery, variants.ToArray());
        if (!product.HasImages)
        {
            diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, "NO_IMAGES", "Product has no gallery or explicit variant image references.", productId, group.First().SourceRecord));
        }

        return product;
    }

    private static void AddGalleryImage(CsvProductRow row, string productId, Dictionary<string, GalleryImage> gallery, List<Diagnostic> diagnostics)
    {
        if (row.ImageUrl is null)
        {
            return;
        }

        var position = ReadPosition(row, productId, diagnostics);
        if (!gallery.TryGetValue(row.ImageUrl, out var existing))
        {
            gallery.Add(row.ImageUrl, new GalleryImage(row.ImageUrl, row.SourceRecord, position));
            return;
        }

        if (position is not null && existing.Position is not null && position != existing.Position)
        {
            diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, "CONFLICTING_IMAGE_POSITION", "Repeated gallery URL has conflicting positions; the smallest valid position is retained.", productId, row.SourceRecord, row.ImageUrl));
        }

        gallery[row.ImageUrl] = existing with { Position = MinimumPosition(existing.Position, position) };
    }

    private static int? MinimumPosition(int? first, int? second) => first is null ? second : second is null ? first : Math.Min(first.Value, second.Value);

    private static int? ReadPosition(CsvProductRow row, string productId, List<Diagnostic> diagnostics)
    {
        if (row.Position is not null && int.TryParse(row.Position, NumberStyles.None, CultureInfo.InvariantCulture, out var position) && position > 0)
        {
            return position;
        }

        var code = row.Position is null ? "MISSING_IMAGE_POSITION" : "INVALID_IMAGE_POSITION";
        diagnostics.Add(new Diagnostic(DiagnosticSeverity.Warning, code, "Gallery image needs a positive integer position; ordered after positioned images.", productId, row.SourceRecord, row.ImageUrl));
        return null;
    }
}
