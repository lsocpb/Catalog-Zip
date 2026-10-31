using CatalogZip.Core.Csv;
using CatalogZip.Core.Planning;

namespace CatalogZip.Core.Tests;

public sealed class PrivateFixtureTests
{
    [PrivateFixtureFact]
    public void Real_export_meets_A01_through_A04_without_live_downloads()
    {
        using var input = File.OpenRead(FixtureFiles.PrivateCsvPath);
        var catalogue = CsvCatalogueReader.Read(input);
        Assert.Equal(26, catalogue.ParsedRecordCount);
        Assert.Equal(17, catalogue.Products.Count);
        Assert.Equal(18, catalogue.Products.SelectMany(product => product.Gallery).Select(image => image.Url).Distinct(StringComparer.Ordinal).Count());
        Assert.Empty(catalogue.Products.SelectMany(product => product.VariantAssociations));
        var plan = ExportPlanner.Create(catalogue);
        Assert.Equal(18, plan.DownloadSources.Count);
        Assert.All(plan.DownloadSources, source => Assert.True(source.IsAllowed));
        Assert.Equal(3, plan.Products.Single(product => product.Handle == "selling-plans-ski-wax").Images.Count);
        Assert.Single(plan.Products.Single(product => product.Handle == "the-complete-snowboard").Images);
        var minimal = plan.Products.Single(product => product.Handle == "the-minimal-snowboard");
        Assert.Empty(minimal.Images);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.ProductId == minimal.ProductId && diagnostic.Code == "NO_IMAGES");
        var wax = catalogue.Products.Single(product => product.Handle == "selling-plans-ski-wax");
        Assert.Equal(new int?[] { 1, 2, 3 }, wax.Gallery.Select(image => image.Position));
        var selected = ExportPlanner.Create(catalogue, [wax.Id]);
        Assert.Equal(17, selected.CatalogueCounts.ProductCount);
        Assert.Equal(1, selected.SelectedCounts.ProductCount);
        Assert.Equal(3, selected.SelectedCounts.UniqueDownloadSourceCount);
    }
}

public sealed class PrivateFixtureFactAttribute : FactAttribute
{
    public PrivateFixtureFactAttribute()
    {
        if (!File.Exists(FixtureFiles.PrivateCsvPath))
        {
            Skip = "Private export unavailable; real-fixture acceptance remains unverified.";
        }
    }
}
