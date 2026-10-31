namespace CatalogZip.Core.Export;

internal static class FileCleanup
{
    internal static string? TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return null;
        }
        catch (IOException)
        {
            return "CLEANUP_FAILED";
        }
        catch (UnauthorizedAccessException)
        {
            return "CLEANUP_FAILED";
        }
    }
}
