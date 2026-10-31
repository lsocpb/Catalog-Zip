using System.Collections.Concurrent;

namespace CatalogZip.Core.Export;

// One context spans downloads, retry waits and packaging. Only actual reads charge the shared budget.
public sealed class ExportContext : IDisposable
{
    private readonly CancellationTokenSource deadline;
    private readonly CancellationTokenSource linked;
    private long receivedBytes;
    private long reportBytes;
    private int budgetExceeded;
    private readonly ConcurrentQueue<string> cleanupErrors = new();
    private readonly ConcurrentDictionary<string, int> failureCounts = new(StringComparer.Ordinal);
    private int processedSources;
    private int successfulSources;
    private readonly object stateLock = new();
    private readonly Action<ExportProgress>? progress;

    public ExportContext(ExportLimits limits, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
        : this(limits, timeProvider, null, cancellationToken) { }

    internal ExportContext(ExportLimits limits, TimeProvider? timeProvider, Action<ExportProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(limits);
        limits.Validate();
        Limits = limits;
        TimeProvider = timeProvider ?? TimeProvider.System;
        this.progress = progress;
        deadline = new CancellationTokenSource(limits.MaximumDuration, TimeProvider);
        linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
    }

    public ExportLimits Limits { get; }
    public TimeProvider TimeProvider { get; }
    public CancellationToken Token => linked.Token;
    public long ReceivedBytes => Interlocked.Read(ref receivedBytes);
    public IReadOnlyList<string> CleanupErrors => cleanupErrors.ToArray();
    public int ProcessedSources => Volatile.Read(ref processedSources);
    public int SuccessfulSources => Volatile.Read(ref successfulSources);
    public IReadOnlyDictionary<string, int> FailureCounts => new SortedDictionary<string, int>(failureCounts, StringComparer.Ordinal);

    internal void RecordCleanupError(string code) => cleanupErrors.Enqueue(code);

    internal void RecordSourceResult(string? errorCode)
    {
        lock (stateLock)
        {
            ThrowIfStopped();
            Interlocked.Increment(ref processedSources);
            if (errorCode is null)
            {
                Interlocked.Increment(ref successfulSources);
            }
            else
            {
                failureCounts.AddOrUpdate(errorCode, 1, (_, count) => count + 1);
            }
            ReportProgress("downloading");
        }
    }

    internal void ReportProgress(string phase) => progress?.Invoke(new ExportProgress(phase, ProcessedSources, SuccessfulSources, ReceivedBytes));

    public void ThrowIfStopped()
    {
        if (Volatile.Read(ref budgetExceeded) != 0 || deadline.IsCancellationRequested)
        {
            throw new ExportFailureException("LIMIT_EXCEEDED", "The export response-byte budget or deadline was exceeded.");
        }

        Token.ThrowIfCancellationRequested();
    }

    internal void AddReceivedBytes(int count)
    {
        bool exceeded;
        lock (stateLock)
        {
            exceeded = Interlocked.Add(ref receivedBytes, count) > Limits.MaximumResponseBytes;
            if (exceeded)
            {
                Interlocked.Exchange(ref budgetExceeded, 1);
            }
        }

        if (exceeded) { linked.Cancel(); }
        ThrowIfStopped();
    }

    internal void AddReportBytes(int count)
    {
        if (count > Limits.MaximumReportBytes - reportBytes)
        {
            throw new ExportFailureException("LIMIT_EXCEEDED", "Uncompressed report bytes exceed the limit.");
        }

        reportBytes += count;
        ThrowIfStopped();
    }

    public void Dispose()
    {
        linked.Dispose();
        deadline.Dispose();
    }
}
