using System.Globalization;
using System.Text;
using CatalogZip.Core.Downloads;
using CatalogZip.Core.Planning;

namespace CatalogZip.Core.Export;

internal static class ArchiveReports
{
    internal static async Task WriteManifestAsync(Stream output, ExportPlan plan, IReadOnlyDictionary<string, DownloadResult> results, ExportContext context)
    {
        await using var writer = new StreamWriter(output, new UTF8Encoding(false), leaveOpen: true);
        await WriteRowAsync(writer, context, "product_id", "handle", "title", "sku", "association_type", "source_record", "image_position", "source_url", "archive_path", "status", "error_code", "bytes", "sha256").ConfigureAwait(false);
        var sources = plan.DownloadSources.ToDictionary(source => source.Id, StringComparer.Ordinal);
        foreach (var product in plan.Products)
        {
            if (!product.HasImages)
            {
                await WriteRowAsync(writer, context, product.ProductId, product.Handle, product.Title, null, null, null, null, null, null, "no_image", "NO_IMAGES", null, null).ConfigureAwait(false);
            }

            foreach (var image in product.Images)
            {
                var result = results[image.SourceId];
                foreach (var association in image.Associations)
                {
                    await WriteRowAsync(writer, context, product.ProductId, product.Handle, product.Title, association.Sku,
                        association.AssociationType == ImageAssociationType.Gallery ? "gallery" : "variant",
                        Number(association.SourceRecord), Number(association.ImagePosition), sources[image.SourceId].Url,
                        result.Succeeded ? image.RelativePathStem + result.Extension : null,
                        result.Succeeded ? "downloaded" : "failed", result.ErrorCode,
                        result.Succeeded ? Number(result.Bytes) : null, result.Succeeded ? result.Sha256 : null).ConfigureAwait(false);
                }
            }
        }

        await writer.FlushAsync(context.Token).ConfigureAwait(false);
    }

    internal static async Task WriteErrorsAsync(Stream output, ExportPlan plan, IReadOnlyDictionary<string, DownloadResult> results, ExportContext context)
    {
        await using var writer = new StreamWriter(output, new UTF8Encoding(false), leaveOpen: true);
        await WriteRowAsync(writer, context, "severity", "code", "product_id", "source_record", "source_url", "message").ConfigureAwait(false);
        var selectedIds = plan.Products.Select(product => product.ProductId).ToHashSet(StringComparer.Ordinal);
        var rows = plan.Diagnostics
            .Where(diagnostic => diagnostic.ProductId is null || selectedIds.Contains(diagnostic.ProductId))
            .ToList();
        var sources = plan.DownloadSources.ToDictionary(source => source.Id, StringComparer.Ordinal);
        foreach (var product in plan.Products)
        {
            foreach (var image in product.Images)
            {
                var result = results[image.SourceId];
                var url = sources[image.SourceId].Url;
                if (result.ErrorCode is not null && !rows.Any(row => row.ProductId == product.ProductId && row.SourceUrl == url && row.Code == result.ErrorCode))
                {
                    rows.Add(new Diagnostic(DiagnosticSeverity.Error, result.ErrorCode, "Image could not be downloaded; no file was archived.", product.ProductId,
                        image.Associations.Min(association => association.SourceRecord), url));
                }

                foreach (var cleanupError in result.CleanupErrors)
                {
                    rows.Add(new Diagnostic(DiagnosticSeverity.Error, cleanupError, "An attempt file could not be removed.", product.ProductId,
                        image.Associations.Min(association => association.SourceRecord), url));
                }
            }
        }

        foreach (var row in rows.OrderBy(row => row.SourceRecord).ThenBy(row => row.ProductId, StringComparer.Ordinal)
            .ThenBy(row => row.Code, StringComparer.Ordinal).ThenBy(row => row.SourceUrl, StringComparer.Ordinal))
        {
            await WriteRowAsync(writer, context, row.Severity == DiagnosticSeverity.Warning ? "warning" : "error", row.Code,
                row.ProductId, Number(row.SourceRecord), row.SourceUrl, row.Message).ConfigureAwait(false);
        }

        await writer.FlushAsync(context.Token).ConfigureAwait(false);
    }

    internal static string Readme(ExportPlan plan, IReadOnlyDictionary<string, DownloadResult> results, long responseBytes)
    {
        var images = plan.Products.Sum(product => product.Images.Count(image => results[image.SourceId].Succeeded));
        var associations = plan.Products.Sum(product => product.Images.Sum(image => image.Associations.Count));
        return string.Create(CultureInfo.InvariantCulture, $"""
            CatalogZip local export

            Selected products: {plan.Products.Count}
            Unique download sources: {plan.DownloadSources.Count}
            Successful download sources: {results.Values.Count(result => result.Succeeded)}
            Failed download sources: {results.Values.Count(result => !result.Succeeded)}
            Actual response-body bytes (including retries/errors): {responseBytes}
            Archive image files (including cross-product copies): {images}
            Manifest image associations (including failures): {associations}
            Manifest no_image records: {plan.Products.Count(product => !product.HasImages)}
            Partial CSV import: {plan.IsPartialImport}

            Files: products/<safe handle folder>/<folder>_<planned index>.<detected extension>.
            Products and files follow the export plan. Gallery positions sort first, then
            unpositioned gallery images, then variant-only images. Failed indices leave gaps.
            A shared source is downloaded once and copied once per applicable product.
            Gallery rows have empty SKU. Explicit variant rows retain source record and SKU;
            a product gallery is never assigned automatically to each SKU.
            Products without images have a no_image manifest record and NO_IMAGES warning.
            Failed images have no archive path, byte count or hash; see errors.csv.

            manifest.csv and errors.csv are UTF-8, quoted CSV with CRLF record separators.
            Spreadsheet protection: an apostrophe is prefixed when a cell, after leading
            whitespace/control/BOM characters, starts with =, +, -, @ or an apostrophe,
            or the cell itself starts with a control character. Remove the added first apostrophe when
            recovering such original text. Quotes/newlines within cells are preserved.

            Supported JPEG/PNG/WebP bytes were not converted or resized. Content type and
            signatures were checked, not full image decoding or malware scanning.
            This is an image export, not a complete shop backup or original-resolution guarantee.
            Source CSV is excluded. Reports contain private catalogue data and source URLs;
            keep this archive private. ZIP timestamps may differ between runs.
            """) + "\n";
    }

    private static string? Number(long? number) => number?.ToString(CultureInfo.InvariantCulture);

    private static async Task WriteRowAsync(StreamWriter writer, ExportContext context, params string?[] fields)
    {
        context.ThrowIfStopped();
        // Quote every field and neutralize formulas independently of CSV quoting.
        var row = string.Join(',', fields.Select(field => "\"" + Protect(field ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal) + "\"")) + "\r\n";
        context.AddReportBytes(Encoding.UTF8.GetByteCount(row));
        await writer.WriteAsync(row.AsMemory(), context.Token).ConfigureAwait(false);
    }

    internal static string Protect(string value)
    {
        var start = 0;
        while (start < value.Length && (char.IsWhiteSpace(value[start]) || char.IsControl(value[start]) || value[start] == '\ufeff'))
        {
            start++;
        }

        var first = value.AsSpan(start);
        return (value.Length != 0 && char.IsControl(value[0]))
            || (first.Length != 0 && first[0] is '=' or '+' or '-' or '@' or '\'') ? "'" + value : value;
    }
}
