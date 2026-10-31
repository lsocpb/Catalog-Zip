namespace CatalogZip.Core.Planning;

public enum ImageAssociationType
{
    Gallery,
    Variant,
}

public sealed record ImageAssociation(ImageAssociationType AssociationType, int SourceRecord, string? Sku, int? ImagePosition);

public sealed record DownloadSource(string Id, string Url, bool IsAllowed, string? ErrorCode);

public sealed record PlannedImage(
    int Index,
    string SourceId,
    string FileNameStem,
    string RelativePathStem,
    string? Extension,
    IReadOnlyList<ImageAssociation> Associations);

public sealed record PlannedProduct(string ProductId, string Handle, string? Title, string Folder, IReadOnlyList<PlannedImage> Images)
{
    public bool HasImages => Images.Count > 0;
}

public sealed record CatalogueCounts(
    int ProductCount,
    int GalleryReferenceCount,
    int VariantAssociationCount,
    int ImageReferenceCount,
    int UniqueDownloadSourceCount,
    int NoImageProductCount);

public sealed record ExportPlan(
    int SchemaVersion,
    int ParsedRecordCount,
    bool IsPartialImport,
    CatalogueCounts CatalogueCounts,
    CatalogueCounts SelectedCounts,
    IReadOnlyList<PlannedProduct> Products,
    IReadOnlyList<DownloadSource> DownloadSources,
    IReadOnlyList<Diagnostic> Diagnostics);
