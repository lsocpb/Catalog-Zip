namespace CatalogZip.Core.Export;

// .NET 10 entry disposal still writes headers/compressor trailers synchronously, even after
// OpenAsync. Buffer only these bounded writes in RAM and drain them before the next async write.
// Nonseekable output uses ZIP data descriptors and avoids synchronous disk header patching.
internal sealed class ArchiveOutputStream(Stream output, CancellationToken jobToken) : Stream
{
    private readonly byte[] pending = new byte[64 * 1024];
    private int pendingCount;

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (buffer.Length > pending.Length - pendingCount)
        {
            throw new IOException("ZIP metadata exceeds the bounded synchronous buffer.");
        }

        buffer.CopyTo(pending.AsSpan(pendingCount));
        pendingCount += buffer.Length;
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await DrainAsync(jobToken).ConfigureAwait(false);
        await output.WriteAsync(buffer, jobToken).ConfigureAwait(false);
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    private async Task DrainAsync(CancellationToken token)
    {
        if (pendingCount != 0)
        {
            await output.WriteAsync(pending.AsMemory(0, pendingCount), token).ConfigureAwait(false);
            pendingCount = 0;
        }
    }

    // A synchronous flush has the same semantics as flushing the in-memory metadata buffer.
    // The archive owner must call FlushAsync after DisposeAsync and before publication.
    public override void Flush() { }

    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await DrainAsync(jobToken).ConfigureAwait(false);
        await output.FlushAsync(jobToken).ConfigureAwait(false);
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
