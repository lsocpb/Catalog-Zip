namespace CatalogZip.Core;

public enum DiagnosticSeverity
{
    Warning,
    Error,
}

public sealed record Diagnostic(
    DiagnosticSeverity Severity,
    string Code,
    string Message,
    string? ProductId = null,
    int? SourceRecord = null,
    string? SourceUrl = null);

public sealed record GalleryImage(string Url, int SourceRecord, int? Position);

public sealed record VariantImageAssociation(string Url, int SourceRecord, string? Sku);

public sealed record Product(
    string Id,
    string Handle,
    string? Title,
    IReadOnlyList<string> Skus,
    IReadOnlyList<GalleryImage> Gallery,
    IReadOnlyList<VariantImageAssociation> VariantAssociations)
{
    public bool HasImages => Gallery.Count > 0 || VariantAssociations.Count > 0;
}

public sealed record Catalogue(
    int ParsedRecordCount,
    IReadOnlyList<Product> Products,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsPartial => Diagnostics.Any(diagnostic => diagnostic.Code == "MISSING_HANDLE");
}
