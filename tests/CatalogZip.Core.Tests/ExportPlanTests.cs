using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CatalogZip.Core.Planning;

namespace CatalogZip.Core.Tests;

public sealed class ExportPlanTests
{
    [Fact]
    public void Shared_gallery_and_explicit_variants_have_exact_associations_and_one_source_per_url()
    {
        var catalogue = FixtureFiles.ReadSynthetic("variants.csv");
        var plan = ExportPlanner.Create(catalogue);
        Assert.Equal(7, plan.ParsedRecordCount);
        Assert.Equal(new CatalogueCounts(3, 3, 4, 7, 3, 1), plan.CatalogueCounts);
        Assert.Equal(plan.CatalogueCounts, plan.SelectedCounts);
        var alpha = Assert.Single(plan.Products, product => product.Handle == "alpha");
        Assert.Equal(3, alpha.Images.Count);
        Assert.Equal("Board, \"Pro\"", alpha.Title);
        Assert.Equal(new ImageAssociation[]
        {
            new(ImageAssociationType.Gallery, 1, null, 1),
            new(ImageAssociationType.Variant, 1, "DUP", null),
            new(ImageAssociationType.Variant, 4, "LAST", null),
        }, alpha.Images[0].Associations);
        Assert.Equal(new ImageAssociation(ImageAssociationType.Gallery, 3, null, 1), Assert.Single(alpha.Images[1].Associations));
        Assert.Equal(new ImageAssociation[]
        {
            new(ImageAssociationType.Variant, 2, "DUP", null),
            new(ImageAssociationType.Variant, 3, null, null),
        }, alpha.Images[2].Associations);
        var beta = Assert.Single(plan.Products, product => product.Handle == "beta");
        Assert.Equal(alpha.Images[0].SourceId, Assert.Single(beta.Images).SourceId);
        Assert.NotEqual(alpha.Images[0].RelativePathStem, beta.Images[0].RelativePathStem);
        Assert.Equal("products/alpha/alpha_01", alpha.Images[0].RelativePathStem);
        Assert.All(plan.Products.SelectMany(product => product.Images), image => Assert.Null(image.Extension));
        Assert.All(plan.DownloadSources, source => Assert.True(source.IsAllowed));
        Assert.Empty(Assert.Single(plan.Products, product => product.Handle == "no-image").Images);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "NO_IMAGES");
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "CONFLICTING_IMAGE_POSITION" && diagnostic.SourceRecord == 2);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "CONFLICTING_TITLE" && diagnostic.SourceRecord == 3);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "MISSING_HANDLE" && diagnostic.SourceRecord == 7);
    }

    [Fact]
    public void Repeated_variant_rows_with_duplicate_or_empty_skus_keep_each_source_record()
    {
        var catalogue = FixtureFiles.ReadText("Handle,Variant SKU,Image Src,Image Position,Variant Image\np,DUP,,,https://cdn.shopify.com/a\np,DUP,,,https://cdn.shopify.com/a\np,,https://cdn.shopify.com/a,1,https://cdn.shopify.com/a\np,,,,https://cdn.shopify.com/a");
        var plan = ExportPlanner.Create(catalogue);
        var image = Assert.Single(Assert.Single(plan.Products).Images);
        Assert.Equal(new ImageAssociation[]
        {
            new(ImageAssociationType.Gallery, 3, null, 1),
            new(ImageAssociationType.Variant, 1, "DUP", null),
            new(ImageAssociationType.Variant, 2, "DUP", null),
            new(ImageAssociationType.Variant, 3, null, null),
            new(ImageAssociationType.Variant, 4, null, null),
        }, image.Associations);
        Assert.Equal(["DUP"], Assert.Single(catalogue.Products).Skus);
        Assert.Equal(5, plan.SelectedCounts.ImageReferenceCount);
        Assert.Single(plan.DownloadSources);
    }

    [Fact]
    public void Gallery_positions_ties_and_invalid_positions_precede_variant_only_images()
    {
        var catalogue = FixtureFiles.ReadText("Handle,Image Src,Image Position,Variant Image\np,https://cdn.shopify.com/missing,,https://cdn.shopify.com/variant-first\np,https://cdn.shopify.com/two,2,\np,https://cdn.shopify.com/tie,2,\np,https://cdn.shopify.com/invalid,0,\np,https://cdn.shopify.com/one,1,\np,https://cdn.shopify.com/two,1,\np,https://cdn.shopify.com/max,2147483647,\np,https://cdn.shopify.com/negative,-1,\np,https://cdn.shopify.com/overflow,2147483648,\np,https://cdn.shopify.com/text,nope,");
        var plan = ExportPlanner.Create(catalogue);
        var sourceById = plan.DownloadSources.ToDictionary(source => source.Id, source => source.Url);
        var images = Assert.Single(plan.Products).Images;
        Assert.Equal(new[] { "two", "one", "tie", "max", "missing", "invalid", "negative", "overflow", "text", "variant-first" },
            images.Select(image => sourceById[image.SourceId].Replace("https://cdn.shopify.com/", "", StringComparison.Ordinal)));
        Assert.Equal(1, plan.Diagnostics.Count(diagnostic => diagnostic.Code == "MISSING_IMAGE_POSITION"));
        Assert.Equal(4, plan.Diagnostics.Count(diagnostic => diagnostic.Code == "INVALID_IMAGE_POSITION"));
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "CONFLICTING_IMAGE_POSITION");
    }

    [Fact]
    public void Exact_url_identity_preserves_query_values_order_and_escaping()
    {
        var urls = new[] { "https://cdn.shopify.com/a?v=1&width=20", "https://cdn.shopify.com/a?width=20&v=1", "https://cdn.shopify.com/a?v=2&width=20", "https://cdn.shopify.com/a?x=%2F", "https://cdn.shopify.com/a?x=%2f" };
        var catalogue = FixtureFiles.ReadText("Handle,Image Src,Image Position\n" + string.Join('\n', urls.Append(urls[0]).Select(url => $"p,{url},1")));
        var plan = ExportPlanner.Create(catalogue);
        Assert.Equal(5, plan.DownloadSources.Count);
        Assert.Equal(urls.Order(StringComparer.Ordinal), plan.DownloadSources.Select(source => source.Url));
        Assert.Equal(5, Assert.Single(plan.Products).Images.Count);
    }

    [Fact]
    public void Blocked_references_keep_their_indices_and_never_guess_an_extension()
    {
        var plan = ExportPlanner.Create(FixtureFiles.ReadText("Handle,Image Src,Image Position\np,not-a-url,1\np,http://cdn.shopify.com/wrong.png,2\np,https://cdn.shopify.com/valid.jpeg,3"));
        var images = Assert.Single(plan.Products).Images;
        Assert.Equal(new[] { 1, 2, 3 }, images.Select(image => image.Index));
        Assert.Equal(new[] { "p_01", "p_02", "p_03" }, images.Select(image => image.FileNameStem));
        Assert.All(images, image => Assert.Null(image.Extension));
        Assert.Equal("INVALID_IMAGE_URL", plan.DownloadSources.Single(source => source.Id == images[0].SourceId).ErrorCode);
        Assert.Equal("UNSUPPORTED_SOURCE", plan.DownloadSources.Single(source => source.Id == images[1].SourceId).ErrorCode);
        Assert.True(plan.DownloadSources.Single(source => source.Id == images[2].SourceId).IsAllowed);
        Assert.Equal(2, plan.Diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
    }

    [Fact]
    public void Folders_are_safe_bounded_unique_and_stable_for_reordering_and_selection()
    {
        var handles = new[] { "A/B", "A?B", "Case", "case", "..", "产品", "CON", "NUL", "PRN", "AUX", "COM1", "Lpt9", "../../escape", "C:\\absolute", "trailing. ", new string('x', 100), new string('x', 99) + "y" };
        static Catalogue Read(IEnumerable<string> handles) => FixtureFiles.ReadText("Handle,Image Src\n" + string.Join('\n', handles.Select(handle => $"{handle},")));
        var catalogue = Read(handles);
        var plan = ExportPlanner.Create(catalogue);
        var reordered = ExportPlanner.Create(Read(handles.Reverse()));
        Assert.Equal(plan.Products.Select(product => (product.ProductId, product.Folder)), reordered.Products.Select(product => (product.ProductId, product.Folder)));
        Assert.Equal(handles.Length, plan.Products.Select(product => product.Folder).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (var product in plan.Products)
        {
            Assert.InRange(product.Folder.Length, 1, 80);
            Assert.Matches("^[A-Za-z0-9_-]+$", product.Folder);
            Assert.DoesNotMatch("^(?i:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$", product.Folder);
            Assert.False(Path.IsPathRooted(product.Folder));
            var subset = ExportPlanner.Create(catalogue, [product.ProductId]);
            Assert.Equal(product.Folder, Assert.Single(subset.Products).Folder);
        }

        foreach (var handle in new[] { "A/B", "A?B", "Case", "case" })
        {
            var suffix = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(handle)))[..8];
            Assert.EndsWith("_" + suffix, plan.Products.Single(product => product.Handle == handle).Folder, StringComparison.Ordinal);
        }

        foreach (var handle in handles.Where(handle => handle.Length > 80))
        {
            var folder = plan.Products.Single(product => product.Handle == handle).Folder;
            Assert.Equal(80, folder.Length);
            Assert.EndsWith("_" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(handle)))[..8], folder, StringComparison.Ordinal);
        }

        Assert.StartsWith("product_", plan.Products.Single(product => product.Handle == "产品").Folder, StringComparison.Ordinal);
    }

    [Fact]
    public void Collision_with_a_natural_hash_suffixed_handle_extends_the_suffix()
    {
        var suffix = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("a/b")))[..8];
        var catalogue = FixtureFiles.ReadText($"Handle,Image Src\na/b,\na?b,\na-b_{suffix},");
        var plan = ExportPlanner.Create(catalogue);
        Assert.Equal(3, plan.Products.Select(product => product.Folder).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.EndsWith(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("a/b")))[..10], plan.Products.Single(product => product.Handle == "a/b").Folder, StringComparison.Ordinal);
    }

    [Fact]
    public void Selection_uses_product_ids_and_separates_selected_counts_from_catalogue_counts()
    {
        var catalogue = FixtureFiles.ReadSynthetic("variants.csv");
        var beta = catalogue.Products.Single(product => product.Handle == "beta");
        var subset = ExportPlanner.Create(catalogue, [beta.Id, beta.Id]);
        Assert.Equal(new CatalogueCounts(3, 3, 4, 7, 3, 1), subset.CatalogueCounts);
        Assert.Equal(new CatalogueCounts(1, 1, 0, 1, 1, 0), subset.SelectedCounts);
        Assert.Single(subset.DownloadSources);
        Assert.Equal(beta.Id, Assert.Single(subset.Products).ProductId);
        Assert.Throws<ArgumentException>(() => ExportPlanner.Create(catalogue, ["beta"]));
        Assert.Throws<ArgumentException>(() => ExportPlanner.Create(catalogue, ["https://cdn.shopify.com/a"]));
        Assert.Throws<ArgumentException>(() => ExportPlanner.Create(catalogue, []));
    }

    [Fact]
    public void Repeated_planning_produces_identical_serialized_output()
    {
        var catalogue = FixtureFiles.ReadSynthetic("variants.csv");
        Assert.Equal(JsonSerializer.Serialize(ExportPlanner.Create(catalogue)), JsonSerializer.Serialize(ExportPlanner.Create(catalogue)));
    }
}
