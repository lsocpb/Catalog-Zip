using System.IO.Compression;
using System.Text;
using CatalogZip.Core.Downloads;
using CatalogZip.Core.Planning;

namespace CatalogZip.Core.Export;

internal static class ArchiveWriter
{
    internal static async Task WriteAsync(Stream output, ExportPlan plan, IReadOnlyDictionary<string, DownloadResult> results, ExportContext context)
    {
        ValidateImages(plan, results, context.Limits);
        using var buffered = new ArchiveOutputStream(output, context.Token);
        var archive = await ZipArchive.CreateAsync(buffered, ZipArchiveMode.Create, leaveOpen: true, Encoding.UTF8, context.Token).ConfigureAwait(false);
        Exception? primaryFailure = null;
        try
        {
            await WriteEntriesAsync(archive, plan, results, context).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            primaryFailure = exception;
            throw;
        }
        finally
        {
            try
            {
                await archive.DisposeAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (primaryFailure is not null && context.Token.IsCancellationRequested)
            {
                // An interrupted ZIP is discarded; cancellation while closing it is expected.
            }
            catch (IOException) when (primaryFailure is not null)
            {
                context.RecordCleanupError("CLEANUP_FAILED");
            }
        }

        await buffered.FlushAsync(context.Token).ConfigureAwait(false);
        context.ThrowIfStopped();
    }

    private static async Task WriteEntriesAsync(ZipArchive archive, ExportPlan plan, IReadOnlyDictionary<string, DownloadResult> results, ExportContext context)
    {
        foreach (var product in plan.Products)
        {
            foreach (var image in product.Images)
            {
                context.ThrowIfStopped();
                var result = results[image.SourceId];
                if (!result.Succeeded)
                {
                    continue;
                }

                var entry = archive.CreateEntry(image.RelativePathStem + result.Extension, CompressionLevel.NoCompression);
                await using var destination = await entry.OpenAsync(context.Token).ConfigureAwait(false);
                await using var source = new FileStream(result.FilePath!, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                if (source.Length != result.Bytes)
                {
                    throw new ExportFailureException("DOWNLOAD_FAILED", "A verified working image changed before packaging.");
                }

                await source.CopyToAsync(destination, context.Token).ConfigureAwait(false);
            }
        }

        await using (var manifest = await archive.CreateEntry("manifest.csv").OpenAsync(context.Token).ConfigureAwait(false))
        {
            await ArchiveReports.WriteManifestAsync(manifest, plan, results, context).ConfigureAwait(false);
        }

        await using (var errors = await archive.CreateEntry("errors.csv").OpenAsync(context.Token).ConfigureAwait(false))
        {
            await ArchiveReports.WriteErrorsAsync(errors, plan, results, context).ConfigureAwait(false);
        }

        await using (var readme = await archive.CreateEntry("README.txt").OpenAsync(context.Token).ConfigureAwait(false))
        {
            var bytes = Encoding.UTF8.GetBytes(ArchiveReports.Readme(plan, results, context.ReceivedBytes));
            context.AddReportBytes(bytes.Length);
            await readme.WriteAsync(bytes, context.Token).ConfigureAwait(false);
        }

        context.ThrowIfStopped();
    }

    private static void ValidateImages(ExportPlan plan, IReadOnlyDictionary<string, DownloadResult> results, ExportLimits limits)
    {
        long total = 0;
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var product in plan.Products)
        {
            foreach (var image in product.Images.Where(image => results[image.SourceId].Succeeded))
            {
                var result = results[image.SourceId];
                var expectedStem = $"products/{product.Folder}/{image.FileNameStem}";
                if (product.Folder.Length is 0 or > 80 || product.Folder.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
                    || !image.FileNameStem.StartsWith(product.Folder + "_", StringComparison.Ordinal)
                    || image.FileNameStem.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
                    || image.RelativePathStem != expectedStem || result.Extension is not (".jpg" or ".png" or ".webp")
                    || !paths.Add(expectedStem + result.Extension))
                {
                    throw new ExportFailureException("INVALID_ARCHIVE_PATH", "An archive path is invalid or duplicated.");
                }

                if (result.Bytes < 0 || result.Bytes > limits.MaximumArchiveBytes - total)
                {
                    throw new ExportFailureException("LIMIT_EXCEEDED", "Duplicated archive image bytes exceed the limit.");
                }

                total += result.Bytes;
                if (paths.Count > limits.MaximumArchiveImages)
                {
                    throw new ExportFailureException("LIMIT_EXCEEDED", "Archive image count exceeds the limit.");
                }
            }
        }
    }
}
