namespace CatalogZip.Core.Export;

public sealed class ExportFailureException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
