namespace CatalogZip.Core.Export;

public enum ExportOutcome
{
    Completed,
    CompletedWithErrors,
    Failed,
    Cancelled,
}

// Safe for ordinary CLI output: no catalogue fields, URLs, file paths or exception text.
public sealed record ExportResult(
    ExportOutcome Outcome,
    string? ErrorCode,
    int SourceCount,
    int ProcessedSourceCount,
    int SuccessfulSourceCount,
    int FailedSourceCount,
    int ArchiveImageCount,
    int ManifestAssociationCount,
    int ManifestRecordCount,
    bool IsPartialImport,
    long ReceivedBytes,
    IReadOnlyDictionary<string, int> SourceErrorCounts,
    IReadOnlyList<string> CleanupErrors);
