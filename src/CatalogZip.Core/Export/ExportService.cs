using CatalogZip.Core.Csv;
using CatalogZip.Core.Downloads;
using CatalogZip.Core.Planning;

namespace CatalogZip.Core.Export;

public sealed class ExportService
{
    private readonly ImageDownloader downloader;
    private readonly ExportLimits limits;
    private readonly TimeProvider timeProvider;
    private readonly Func<DirectoryInfo> createWorkspace;
    private readonly Func<string, Stream> createArchiveOutput;

    public ExportService(ImageDownloader downloader, ExportLimits? limits = null, TimeProvider? timeProvider = null)
        : this(downloader, limits, timeProvider, () => Directory.CreateTempSubdirectory("catalogzip-")) { }

    public ExportService(ImageDownloader downloader, ExportLimits? limits, TimeProvider? timeProvider, Func<DirectoryInfo> createWorkspace,
        Func<string, Stream>? createArchiveOutput = null)
    {
        ArgumentNullException.ThrowIfNull(downloader);
        this.downloader = downloader;
        this.limits = limits ?? new ExportLimits();
        this.limits.Validate();
        this.timeProvider = timeProvider ?? TimeProvider.System;
        this.createWorkspace = createWorkspace;
        this.createArchiveOutput = createArchiveOutput ?? (path => new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous));
    }

    public Task<ExportResult> ExportAsync(string inputPath, string outputPath, IEnumerable<string>? selectedProductIds = null,
        bool overwrite = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputPath);
        return ExecuteAsync(inputPath, outputPath, selectedProductIds, overwrite, null, null, cancellationToken);
    }

    public Task<ExportResult> ExportPlanAsync(ExportPlan plan, string outputPath, Action<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return ExecuteAsync(null, outputPath, null, false, plan, progress, cancellationToken);
    }

    private async Task<ExportResult> ExecuteAsync(string? inputPath, string outputPath, IEnumerable<string>? selectedProductIds,
        bool overwrite, ExportPlan? snapshot, Action<ExportProgress>? progress, CancellationToken cancellationToken)
    {
        using var context = new ExportContext(limits, timeProvider, progress, cancellationToken);
        string? temporaryArchive = null;
        DirectoryInfo? workingDirectory = null;
        ExportPlan? plan = null;
        var outcome = ExportOutcome.Failed;
        string? error = null;
        var archiveImages = 0;
        var associations = 0;
        var manifestRecords = 0;
        try
        {
            context.ThrowIfStopped();
            var input = inputPath is null ? null : Path.GetFullPath(inputPath);
            var output = Path.GetFullPath(outputPath);
            if (string.Equals(input, output, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            {
                throw new ExportFailureException("INVALID_ARGUMENT", "Input and output paths must differ.");
            }

            if (Directory.Exists(output) || (!overwrite && File.Exists(output)))
            {
                throw new ExportFailureException("OUTPUT_EXISTS", "Output already exists.");
            }

            var outputDirectory = Path.GetDirectoryName(output);
            if (string.IsNullOrEmpty(outputDirectory) || !Directory.Exists(outputDirectory))
            {
                throw new ExportFailureException("IO_ERROR", "Output directory does not exist.");
            }

            if (input is not null && string.Equals(ResolvePath(input), ResolvePath(output), StringComparison.OrdinalIgnoreCase))
            {
                throw new ExportFailureException("INVALID_ARGUMENT", "Input and output paths must differ.");
            }

            await using var inputFile = input is null ? null : new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (snapshot is null)
            {
                using var csv = await ReadInputAsync(inputFile!, context).ConfigureAwait(false);
                var catalogue = CsvCatalogueReader.Read(csv, limits.MaximumRecords, context.Token);
                plan = ExportPlanner.Create(catalogue, selectedProductIds);
            }
            else { plan = snapshot; }
            ValidatePlan(plan);
            context.ThrowIfStopped();
            workingDirectory = createWorkspace();
            context.ReportProgress("downloading");
            var downloads = await downloader.DownloadAsync(plan.DownloadSources, workingDirectory.FullName, context).ConfigureAwait(false);
            var results = downloads.ToDictionary(result => result.SourceId, StringComparer.Ordinal);
            if (!downloads.Any(result => result.Succeeded))
            {
                throw new ExportFailureException("NO_IMAGES_DOWNLOADED", "No images were successfully downloaded.");
            }

            context.ReportProgress("packaging");
            temporaryArchive = Path.Combine(outputDirectory, ".catalogzip-" + Guid.NewGuid().ToString("N") + ".tmp");
            await using (var target = createArchiveOutput(temporaryArchive))
            {
                await ArchiveWriter.WriteAsync(target, plan, results, context).ConfigureAwait(false);
                await target.FlushAsync(context.Token).ConfigureAwait(false);
            }

            context.ThrowIfStopped();
            // Same-directory rename publishes only a completely closed ZIP; a competing output
            // creator is protected by Move's overwrite=false even after the early existence check.
            File.Move(temporaryArchive, output, overwrite);
            temporaryArchive = null;
            archiveImages = plan.Products.Sum(product => product.Images.Count(image => results[image.SourceId].Succeeded));
            associations = plan.Products.Sum(product => product.Images.Sum(image => image.Associations.Count));
            manifestRecords = associations + plan.Products.Count(product => !product.HasImages);
            outcome = downloads.All(result => result.Succeeded) ? ExportOutcome.Completed : ExportOutcome.CompletedWithErrors;
        }
        catch (OperationCanceledException)
        {
            try
            {
                context.ThrowIfStopped();
            }
            catch (ExportFailureException exception)
            {
                error = exception.Code;
            }
            catch (OperationCanceledException)
            {
                outcome = ExportOutcome.Cancelled;
                error = "JOB_INTERRUPTED";
            }
        }
        catch (ExportFailureException exception)
        {
            error = exception.Code;
        }
        catch (CatalogueInputException exception)
        {
            error = exception.Code;
        }
        catch (ArgumentException)
        {
            error = "INVALID_ARGUMENT";
        }
        catch (IOException)
        {
            error = "IO_ERROR";
        }
        catch (UnauthorizedAccessException)
        {
            error = "IO_ERROR";
        }
        finally
        {
            if (temporaryArchive is not null && FileCleanup.TryDelete(temporaryArchive) is string cleanupError)
            {
                context.RecordCleanupError(cleanupError);
            }

            if (workingDirectory is not null)
            {
                try
                {
                    workingDirectory.Delete(recursive: true);
                }
                catch (IOException) { context.RecordCleanupError("CLEANUP_FAILED"); }
                catch (UnauthorizedAccessException) { context.RecordCleanupError("CLEANUP_FAILED"); }
            }
        }

        if (outcome == ExportOutcome.Completed && context.CleanupErrors.Count != 0)
        {
            outcome = ExportOutcome.CompletedWithErrors;
        }

        return new ExportResult(outcome, error, plan?.DownloadSources.Count ?? 0, context.ProcessedSources,
            context.SuccessfulSources, context.ProcessedSources - context.SuccessfulSources, archiveImages, associations, manifestRecords,
            plan?.IsPartialImport ?? false, context.ReceivedBytes, context.FailureCounts, context.CleanupErrors);
    }

    public void ValidatePlan(ExportPlan plan)
    {
        if (plan.Products.Count > limits.MaximumProducts || plan.DownloadSources.Count > limits.MaximumSources
            || plan.Products.Sum(product => (long)product.Images.Count) > limits.MaximumArchiveImages)
        {
            throw new ExportFailureException("LIMIT_EXCEEDED", "Selected products, sources or planned archive image count exceed limits.");
        }

        if (!plan.DownloadSources.Any(source => source.IsAllowed))
        {
            throw new ExportFailureException("NO_EXPORTABLE_IMAGES", "Selection has no permitted image sources.");
        }
    }

    // Resolve each existing path component, including directory links. This is a
    // conservative preflight, not a defence against concurrent filesystem changes.
    private static string ResolvePath(string path)
    {
        var root = Path.GetPathRoot(path)!;
        var current = root;
        var parts = path[root.Length..].Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        foreach (var part in parts.Where(part => part.Length != 0))
        {
            current = Path.Combine(current, part);
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.LinkTarget is not null)
            {
                current = info.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? current;
            }
        }

        return Path.GetFullPath(current);
    }

    private async Task<MemoryStream> ReadInputAsync(FileStream input, ExportContext context)
    {
        if (input.Length > limits.MaximumInputBytes)
        {
            throw new ExportFailureException("LIMIT_EXCEEDED", "CSV exceeds the input byte limit.");
        }

        var csv = new MemoryStream();
        try
        {
            var buffer = new byte[64 * 1024];
            while (true)
            {
                var read = await input.ReadAsync(buffer, context.Token).ConfigureAwait(false);
                if (read == 0) { break; }
                if (csv.Length + read > limits.MaximumInputBytes)
                {
                    throw new ExportFailureException("LIMIT_EXCEEDED", "CSV exceeds the input byte limit.");
                }

                await csv.WriteAsync(buffer.AsMemory(0, read), context.Token).ConfigureAwait(false);
            }

            csv.Position = 0;
            return csv;
        }
        catch
        {
            csv.Dispose();
            throw;
        }
    }
}
