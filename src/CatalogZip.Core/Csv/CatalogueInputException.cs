namespace CatalogZip.Core.Csv;

public sealed class CatalogueInputException(string code, string message, int? sourceRecord = null) : Exception(message)
{
    public string Code { get; } = code;

    public int? SourceRecord { get; } = sourceRecord;
}
