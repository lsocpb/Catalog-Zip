using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace CatalogZip.Api.Tests;

public sealed class DownloadControl
{
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool Fail { get; init; }
    public CancellationToken WriteToken { get; set; }
}

internal sealed class DownloadFilter(DownloadControl control) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, nextMiddleware) =>
        {
            if (!context.Request.Path.Value!.EndsWith("/download", StringComparison.Ordinal)) { await nextMiddleware(context); return; }
            var original = context.Response.Body;
            await using var stream = new ControlledResponse(original, control);
            context.Response.Body = stream;
            try { await nextMiddleware(context); }
            finally { context.Response.Body = original; }
        });
        next(app);
    };
}

internal sealed class ControlledResponse(Stream inner, DownloadControl control) : Stream
{
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        control.WriteToken = cancellationToken;
        control.Entered.TrySetResult();
        await control.Release.Task.WaitAsync(cancellationToken);
        if (control.Fail) { throw new IOException("Controlled response failure"); }
        await inner.WriteAsync(buffer, cancellationToken);
    }
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    public override void Flush() => inner.Flush();
    public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
