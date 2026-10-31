using CatalogZip.Core;
using CatalogZip.Core.Csv;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace CatalogZip.Api;

public sealed class UploadReader(ApiOptions options) : IDisposable
{
    private readonly SemaphoreSlim slots = new(2);

    public async Task<Catalogue> ReadAsync(HttpRequest request)
    {
        if (!await slots.WaitAsync(0, request.HttpContext.RequestAborted)) { throw new ApiException(429, "UPLOAD_BUSY"); }
        try
        {
            if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var type) || !type.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase))
            { throw new ApiException(400, "INVALID_UPLOAD"); }
            var boundary = HeaderUtilities.RemoveQuotes(type.Boundary).Value;
            if (string.IsNullOrEmpty(boundary) || boundary.Length > 70) { throw new ApiException(400, "INVALID_UPLOAD"); }
            using var csv = await ReadMultipartAsync(request, boundary);
            return CsvCatalogueReader.Read(csv, options.Export.MaximumRecords, request.HttpContext.RequestAborted);
        }
        catch (CatalogueInputException ex) { throw new ApiException(ex.Code == "LIMIT_EXCEEDED" ? 413 : 400, ex.Code); }
        finally { slots.Release(); }
    }

    // Only request-body/multipart IO is mapped to a client error. Parsing and
    // persistence run outside this boundary; no filesystem write occurs here.
    private async Task<MemoryStream> ReadMultipartAsync(HttpRequest request, string boundary)
    {
        var csv = new MemoryStream();
        try
        {
            using var body = new BoundedReadStream(request.Body, options.Export.MaximumInputBytes + 64 * 1024);
            var reader = new MultipartReader(boundary, body) { HeadersCountLimit = 8, HeadersLengthLimit = 8192 };
            var section = await reader.ReadNextSectionAsync(request.HttpContext.RequestAborted);
            if (section is null || !ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)
                || !disposition.DispositionType.Equals("form-data", StringComparison.OrdinalIgnoreCase) || HeaderUtilities.RemoveQuotes(disposition.Name).Value != "file")
            { throw new ApiException(400, "INVALID_UPLOAD"); }
            var buffer = new byte[64 * 1024];
            while (true)
            {
                var count = await section.Body.ReadAsync(buffer, request.HttpContext.RequestAborted);
                if (count == 0) { break; }
                if (csv.Length + count > options.Export.MaximumInputBytes) { throw new ApiException(413, "LIMIT_EXCEEDED"); }
                await csv.WriteAsync(buffer.AsMemory(0, count), request.HttpContext.RequestAborted);
            }
            if (await reader.ReadNextSectionAsync(request.HttpContext.RequestAborted) is not null) { throw new ApiException(400, "INVALID_UPLOAD"); }
            // Drain epilogue as well: the envelope has its own actual-read budget.
            while (await body.ReadAsync(buffer, request.HttpContext.RequestAborted) != 0) { }
            csv.Position = 0;
            return csv;
        }
        catch (Exception exception) when ((exception is IOException or InvalidDataException) && !request.HttpContext.RequestAborted.IsCancellationRequested)
        {
            csv.Dispose();
            throw new ApiException(400, "INVALID_UPLOAD");
        }
        catch { csv.Dispose(); throw; }
    }

    public void Dispose() => slots.Dispose();
}

internal sealed class BoundedReadStream(Stream inner, long limit) : Stream
{
    private long read;
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var count = await inner.ReadAsync(buffer, cancellationToken);
        read += count;
        if (read > limit) { throw new ApiException(413, "LIMIT_EXCEEDED"); }
        return count;
    }
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override void Flush() => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
