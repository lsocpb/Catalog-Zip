namespace CatalogZip.Core.Export;

public sealed record ExportProgress(string Phase, int ProcessedSources, int SuccessfulSources, long ReceivedBytes);
