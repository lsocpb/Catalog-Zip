namespace CatalogZip.Core.Downloads;

public sealed record DownloadResult(string SourceId, string? FilePath, string? Extension, long Bytes, string? Sha256,
    string? ErrorCode, int Attempts, IReadOnlyList<string> CleanupErrors, int? HttpStatus = null)
{
    public bool Succeeded => FilePath is not null && ErrorCode is null;
}
