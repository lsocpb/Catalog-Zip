namespace CatalogZip.Core.Export;

public sealed record ExportLimits
{
    public long MaximumInputBytes { get; init; } = 5 * 1024 * 1024;
    public int MaximumRecords { get; init; } = 10_000;
    public int MaximumProducts { get; init; } = 100;
    public int MaximumSources { get; init; } = 500;
    public long MaximumImageBytes { get; init; } = 20 * 1024 * 1024;
    public long MaximumResponseBytes { get; init; } = 250 * 1024 * 1024;
    public int MaximumArchiveImages { get; init; } = 1_000;
    public long MaximumArchiveBytes { get; init; } = 500 * 1024 * 1024;
    public long MaximumReportBytes { get; init; } = 20 * 1024 * 1024;
    public int Concurrency { get; init; } = 2;
    public int MaximumAttempts { get; init; } = 3;
    public TimeSpan MaximumDuration { get; init; } = TimeSpan.FromMinutes(10);
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromMilliseconds(250);
    public TimeSpan MaximumRetryDelay { get; init; } = TimeSpan.FromSeconds(10);

    internal void Validate()
    {
        if (MaximumInputBytes <= 0 || MaximumRecords <= 0 || MaximumProducts <= 0 || MaximumSources <= 0
            || MaximumImageBytes <= 0 || MaximumResponseBytes <= 0 || MaximumArchiveImages <= 0 || MaximumArchiveBytes <= 0 || MaximumReportBytes <= 0
            || Concurrency is < 1 or > 2 || MaximumAttempts is < 1 or > 3
            || MaximumDuration <= TimeSpan.Zero || AttemptTimeout <= TimeSpan.Zero
            || RetryDelay < TimeSpan.Zero || MaximumRetryDelay < RetryDelay
            || MaximumDuration.TotalMilliseconds > uint.MaxValue - 1 || AttemptTimeout.TotalMilliseconds > uint.MaxValue - 1
            || MaximumRetryDelay.TotalMilliseconds > uint.MaxValue - 1)
        {
            throw new ArgumentException("Export limits must be positive, with at most two downloads and three attempts.");
        }
    }
}
