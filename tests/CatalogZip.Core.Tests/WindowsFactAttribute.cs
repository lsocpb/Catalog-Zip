namespace CatalogZip.Core.Tests;

internal sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows()) { Skip = "Requires Windows filesystem semantics."; }
    }
}
