using CatalogZip.Core.Export;

namespace CatalogZip.Api;

public sealed class ApiOptions
{
    public string Origin { get; set; } = "https://localhost:7240";
    public string DataRoot { get; set; } = ".local/catalogzip";
    // Empty means direct HTTPS only; otherwise trust exactly this reverse proxy.
    public string? TrustedProxy { get; set; }
    public int QueueCapacity { get; set; } = 5;
    public int ImportsPerSession { get; set; } = 5;
    public int MaxImports { get; set; } = 100;
    public int MaxSessions { get; set; } = 1000;
    public int StartsPerSessionHour { get; set; } = 5;
    public int StartsPerIpHour { get; set; } = 20;
    public int StartsGlobalHour { get; set; } = 60;
    public long StorageBudgetBytes { get; set; } = 8L * 1024 * 1024 * 1024;
    public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromHours(24);
    public TimeSpan ImportLifetime { get; set; } = TimeSpan.FromHours(1);
    public TimeSpan ResultLifetime { get; set; } = TimeSpan.FromHours(1);
    public TimeSpan MetadataLifetime { get; set; } = TimeSpan.FromDays(7);
    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromMinutes(1);
    public TimeSpan DownloadTimeout { get; set; } = TimeSpan.FromMinutes(5);
    public int MaxDownloadLeases { get; set; } = 8;
    public ExportLimits Export { get; set; } = new();
    public long PreviewImageBytes { get; set; } = 1024 * 1024;
    public long PreviewCacheBytes { get; set; } = 32 * 1024 * 1024;
    public int PreviewSourcesPerImport { get; set; } = 100;
    public int PreviewStartsPerSessionHour { get; set; } = 120;
    public int PreviewStartsGlobalHour { get; set; } = 600;
    public TimeSpan PreviewTimeout { get; set; } = TimeSpan.FromSeconds(10);

    public long JobReservation => checked(Export.MaximumResponseBytes + Export.MaximumArchiveBytes + Export.MaximumReportBytes + 16 * 1024 * 1024);

    public void Validate()
    {
        using var context = new ExportContext(Export);
        if (!Uri.TryCreate(Origin, UriKind.Absolute, out var uri) || uri.Scheme != "https"
            || uri.GetLeftPart(UriPartial.Authority) != Origin || string.IsNullOrWhiteSpace(DataRoot)
            || (!string.IsNullOrEmpty(TrustedProxy) && !System.Net.IPAddress.TryParse(TrustedProxy, out _))
            || QueueCapacity < 1 || ImportsPerSession < 1 || MaxImports < ImportsPerSession || MaxSessions < 1
            || StartsPerSessionHour < 1 || StartsPerIpHour < 1 || StartsGlobalHour < 1 || MaxDownloadLeases < 1
            || PreviewImageBytes is < 1 or > 2 * 1024 * 1024 || PreviewCacheBytes < PreviewImageBytes || PreviewCacheBytes > 64 * 1024 * 1024
            || PreviewSourcesPerImport is < 1 or > 100 || PreviewStartsPerSessionHour < 1 || PreviewStartsGlobalHour < 1
            || PreviewTimeout <= TimeSpan.Zero || PreviewTimeout > TimeSpan.FromSeconds(30)
            || StorageBudgetBytes < JobReservation || SessionLifetime <= TimeSpan.Zero || ImportLifetime <= TimeSpan.Zero
            || ResultLifetime <= TimeSpan.Zero || MetadataLifetime < TimeSpan.FromHours(1)
            || CleanupInterval <= TimeSpan.Zero || DownloadTimeout <= TimeSpan.Zero || DownloadTimeout.TotalMilliseconds > uint.MaxValue - 1)
        {
            throw new InvalidOperationException("Invalid CatalogZip limits, storage or HTTPS origin configuration.");
        }
    }
}
