using CatalogZip.Core.Downloads;
using CatalogZip.Core.Export;
using CatalogZip.Core.Planning;

namespace CatalogZip.Api;

public sealed class ExportWorker(Lifecycle lifecycle, PrivateFiles files, ApiOptions options, TimeProvider clock, ImageDownloader downloader,
    ILogger<ExportWorker> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(WorkAsync(stoppingToken), MaintainAsync(stoppingToken));

    private async Task WorkAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            var job = await lifecycle.ClaimAsync(cancellation);
            if (job is null)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(200), clock, stoppingToken);
                continue;
            }
            ExportProgress? latest = null;
            ExportResult result;
            try
            {
                var remaining = TimeSpan.FromMilliseconds(Math.Max(1, job.Deadline - lifecycle.Now));
                var exporter = new ExportService(downloader, options.Export with { MaximumDuration = remaining }, clock, () => files.Workspace(job.Id));
                Directory.CreateDirectory(files.JobDirectory(job.Id));
                var execution = exporter.ExportPlanAsync(Lifecycle.Decode<ExportPlan>(job.PlanJson!), files.Archive(job.Id),
                    progress => Volatile.Write(ref latest, progress), cancellation.Token);
                ExportProgress? saved = null;
                while (!execution.IsCompleted)
                {
                    if (stoppingToken.IsCancellationRequested) { await execution; break; }
                    var progress = Volatile.Read(ref latest);
                    if (progress is not null && progress != saved)
                    {
                        await lifecycle.ProgressAsync(job.Id, progress);
                        saved = progress;
                    }
                    // Cancellation reaches Core directly; polling only batches persistent progress.
                    await Task.WhenAny(execution, Task.Delay(TimeSpan.FromMilliseconds(200), clock, stoppingToken));
                }
                result = await execution;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                ApiLog.ExportFailed(logger, job.Id);
                result = new ExportResult(ExportOutcome.Failed, "INTERNAL_ERROR", job.SourceCount, latest?.ProcessedSources ?? 0,
                    latest?.SuccessfulSources ?? 0, (latest?.ProcessedSources ?? 0) - (latest?.SuccessfulSources ?? 0), 0, 0, 0, false,
                    latest?.ReceivedBytes ?? 0, new Dictionary<string, int>(), []);
            }
            result = await lifecycle.CompleteAsync(job.Id, result, stoppingToken.IsCancellationRequested);
            await lifecycle.CleanupAsync();
            ApiLog.ExportFinished(logger, job.Id, result.Outcome, result.ProcessedSourceCount, result.SuccessfulSourceCount);
        }
    }

    private async Task MaintainAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await lifecycle.CleanupAsync();
            await Task.Delay(options.CleanupInterval, clock, stoppingToken);
        }
    }
}
