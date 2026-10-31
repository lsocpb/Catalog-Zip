using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CatalogZip.Core.Planning;

public static class ExportPlanner
{
    public static ExportPlan Create(Catalogue catalogue, IEnumerable<string>? selectedProductIds = null)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        var selectedIds = selectedProductIds?.ToHashSet(StringComparer.Ordinal);
        var knownIds = catalogue.Products.Select(product => product.Id).ToHashSet(StringComparer.Ordinal);
        if (selectedIds is not null && (selectedIds.Count == 0 || !selectedIds.IsSubsetOf(knownIds)))
        {
            throw new ArgumentException("Selection must contain known product IDs and cannot be empty.", nameof(selectedProductIds));
        }

        var folders = ProductFolders.Create(catalogue.Products);
        var selected = catalogue.Products.Where(product => selectedIds is null || selectedIds.Contains(product.Id)).OrderBy(product => product.Handle, StringComparer.Ordinal).ToArray();
        var diagnostics = catalogue.Diagnostics.ToList();
        var sources = new Dictionary<string, DownloadSource>(StringComparer.Ordinal);
        var products = selected.Select(product => PlanProduct(product, folders[product.Id], sources, diagnostics)).ToArray();
        return new ExportPlan(1, catalogue.ParsedRecordCount, catalogue.IsPartial, Count(catalogue.Products), Count(selected), products,
            sources.Values.OrderBy(source => source.Url, StringComparer.Ordinal).ToArray(),
            diagnostics.OrderBy(diagnostic => diagnostic.SourceRecord).ThenBy(diagnostic => diagnostic.ProductId, StringComparer.Ordinal).ThenBy(diagnostic => diagnostic.Code, StringComparer.Ordinal).ToArray());
    }

    private static PlannedProduct PlanProduct(Product product, string folder, Dictionary<string, DownloadSource> sources, List<Diagnostic> diagnostics)
    {
        var gallery = product.Gallery.OrderBy(image => image.Position is null).ThenBy(image => image.Position).ThenBy(image => image.SourceRecord);
        var urls = gallery.Select(image => image.Url).Concat(product.VariantAssociations.OrderBy(association => association.SourceRecord).Select(association => association.Url)).Distinct(StringComparer.Ordinal);
        var images = new List<PlannedImage>();
        foreach (var url in urls)
        {
            var source = GetSource(url, sources);
            var associations = GetAssociations(product, url);
            if (source.ErrorCode is not null)
            {
                diagnostics.Add(new Diagnostic(DiagnosticSeverity.Error, source.ErrorCode,
                    source.ErrorCode == "INVALID_IMAGE_URL" ? "Image reference is not a valid absolute URL." : "Image source requires HTTPS, port 443, host cdn.shopify.com, no credentials and no fragment.",
                    product.Id, associations.Min(association => association.SourceRecord), url));
            }

            var index = images.Count + 1;
            var stem = folder + "_" + index.ToString("D2", CultureInfo.InvariantCulture);
            images.Add(new PlannedImage(index, source.Id, stem, $"products/{folder}/{stem}", null, associations));
        }

        return new PlannedProduct(product.Id, product.Handle, product.Title, folder, images.ToArray());
    }

    private static DownloadSource GetSource(string url, Dictionary<string, DownloadSource> sources)
    {
        if (!sources.TryGetValue(url, out var source))
        {
            var error = ImageUrlPolicy.GetErrorCode(url);
            source = new DownloadSource("s_" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(url))), url, error is null, error);
            sources.Add(url, source);
        }

        return source;
    }

    private static ImageAssociation[] GetAssociations(Product product, string url)
    {
        var associations = new List<ImageAssociation>();
        var galleryImage = product.Gallery.FirstOrDefault(image => image.Url == url);
        if (galleryImage is not null)
        {
            associations.Add(new ImageAssociation(ImageAssociationType.Gallery, galleryImage.SourceRecord, null, galleryImage.Position));
        }

        associations.AddRange(product.VariantAssociations.Where(association => association.Url == url).OrderBy(association => association.SourceRecord)
            .Select(association => new ImageAssociation(ImageAssociationType.Variant, association.SourceRecord, association.Sku, null)));
        return associations.ToArray();
    }

    public static CatalogueCounts Count(IReadOnlyList<Product> products)
    {
        ArgumentNullException.ThrowIfNull(products);
        var galleryCount = products.Sum(product => product.Gallery.Count);
        var variantCount = products.Sum(product => product.VariantAssociations.Count);
        var sourceCount = products.SelectMany(product => product.Gallery.Select(image => image.Url).Concat(product.VariantAssociations.Select(association => association.Url))).Distinct(StringComparer.Ordinal).Count();
        return new CatalogueCounts(products.Count, galleryCount, variantCount, galleryCount + variantCount, sourceCount, products.Count(product => !product.HasImages));
    }
}
