using CatalogZip.Core;
using CatalogZip.Core.Export;
using CatalogZip.Core.Planning;

namespace CatalogZip.Api;

public static class ApiEndpoints
{
    public const string CookieName = "__Host-CatalogZip";

    public static void MapCatalogZip(this WebApplication app)
    {
        app.MapGet("/api/session", async (HttpContext context, Lifecycle lifecycle, ApiOptions options) =>
        {
            var token = await lifecycle.BootstrapAsync(context.Request.Cookies[CookieName]);
            context.Response.Cookies.Append(CookieName, token, new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                MaxAge = options.SessionLifetime,
                IsEssential = true,
            });
            return Results.NoContent();
        });
        app.MapPost("/api/imports", async (HttpContext context, UploadReader uploads, Lifecycle lifecycle) =>
        {
            var upload = await uploads.ReadAsync(context.Request);
            var row = await lifecycle.AddImportAsync(Session(context), upload.Catalogue, upload.FileName);
            return Results.Created($"/api/imports/{row.Id}", Preview(row));
        });
        app.MapGet("/api/imports/{id}", async (string id, HttpContext context, Lifecycle lifecycle) => Results.Ok(Preview(await lifecycle.ImportAsync(Session(context), id))));
        app.MapGet("/api/imports/{id}/products/{productId}/preview", async (string id, string productId, HttpContext context, Lifecycle lifecycle, ImportPreviews previews) =>
            await previews.ServeAsync(Session(context), id, productId, context, lifecycle));
        app.MapDelete("/api/imports/{id}", async (string id, HttpContext context, Lifecycle lifecycle) =>
        {
            await lifecycle.DeleteImportAsync(Session(context), id);
            return Results.NoContent();
        });
        app.MapPost("/api/exports", async (ExportRequest request, HttpContext context, Lifecycle lifecycle, ExportService exporter) =>
        {
            var key = context.Request.Headers["Idempotency-Key"].ToString();
            var job = await lifecycle.EnqueueAsync(Session(context), Lifecycle.Hash(context.Connection.RemoteIpAddress?.ToString() ?? "local"), key, request, exporter);
            var url = $"/api/exports/{job.Id}";
            return Results.Accepted(url, new { jobId = job.Id, statusUrl = url });
        });
        app.MapGet("/api/exports/{id}", async (string id, HttpContext context, Lifecycle lifecycle) =>
        {
            var job = await lifecycle.JobAsync(Session(context), id);
            return Results.Ok(new
            {
                jobId = job.Id,
                state = job.State,
                errorCode = job.ErrorCode,
                sourceCount = job.SourceCount,
                processed = job.Processed,
                succeeded = job.Succeeded,
                failed = job.Processed - job.Succeeded,
                receivedBytes = job.ReceivedBytes,
                createdAt = DateTimeOffset.FromUnixTimeMilliseconds(job.Created),
                deadline = DateTimeOffset.FromUnixTimeMilliseconds(job.Deadline),
                expiresAt = job.Expires is long expiry ? (DateTimeOffset?)DateTimeOffset.FromUnixTimeMilliseconds(expiry) : null,
                cancelRequested = job.CancelRequested,
                downloadAvailable = job.State is "completed" or "completed_with_errors",
                summary = job.ResultJson is null ? null : Lifecycle.Decode<ExportResult>(job.ResultJson),
            });
        });
        app.MapPost("/api/exports/{id}/cancel", async (string id, HttpContext context, Lifecycle lifecycle) =>
        {
            await lifecycle.CancelAsync(Session(context), id, false);
            return Results.NoContent();
        });
        app.MapDelete("/api/exports/{id}", async (string id, HttpContext context, Lifecycle lifecycle) =>
        {
            await lifecycle.CancelAsync(Session(context), id, true);
            await lifecycle.CleanupAsync();
            return Results.NoContent();
        });
        app.MapGet("/api/exports/{id}/download", DownloadAsync);
        app.MapGet("/api/exports/{id}/contents", async (string id, HttpContext context, Lifecycle lifecycle, ArchivePreviewService previews) =>
        {
            if (context.Request.Query.Count != 0) { throw new ApiException(400, "INVALID_REQUEST"); }
            return Results.Ok(await previews.ContentsAsync(Session(context), id, lifecycle, context));
        });
        app.MapGet("/api/exports/{id}/images/{fileId}", async (string id, string fileId, HttpContext context, Lifecycle lifecycle, ArchivePreviewService previews) =>
            await previews.ImageAsync(Session(context), id, fileId, context, lifecycle));
    }

    private static string Session(HttpContext context) => (string)context.Items["session"]!;

    private static object Preview(ImportRow row)
    {
        var catalogue = Lifecycle.Decode<Catalogue>(row.CatalogueJson);
        var plan = ExportPlanner.Create(catalogue);
        var planned = plan.Products.ToDictionary(p => p.ProductId, StringComparer.Ordinal);
        return new
        {
            importId = row.Id,
            fileName = row.FileName,
            expiresAt = DateTimeOffset.FromUnixTimeMilliseconds(row.Expires),
            catalogue.ParsedRecordCount,
            catalogue.IsPartial,
            counts = plan.CatalogueCounts,
            products = catalogue.Products.Select(p => new
            {
                productId = p.Id,
                p.Handle,
                p.Title,
                p.Skus,
                p.HasImages,
                imageCount = planned[p.Id].Images.Count,
                thumbnailUrl = p.HasImages ? $"/api/imports/{row.Id}/products/{p.Id}/preview" : null
            }),
            diagnostics = plan.Diagnostics.Select(d => new { d.Severity, d.Code, d.Message, d.ProductId, d.SourceRecord }),
        };
    }

    private static async Task DownloadAsync(string id, HttpContext context, Lifecycle lifecycle, ApiOptions options, TimeProvider clock)
    {
        await using var lease = await lifecycle.OpenDownloadAsync(Session(context), id);
        using var timeout = new CancellationTokenSource(options.DownloadTimeout, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, context.RequestAborted);
        // Abort also unblocks a transport stalled in WriteAsync; finally always releases the lease.
        using var abort = linked.Token.Register(context.Abort);
        context.Response.ContentType = "application/zip";
        context.Response.ContentLength = lease.Stream.Length;
        context.Response.Headers.ContentDisposition = $"attachment; filename={lease.FileName}";
        try { await lease.Stream.CopyToAsync(context.Response.Body, linked.Token); }
        catch (OperationCanceledException) when (linked.IsCancellationRequested) { context.Abort(); }
        catch (IOException) { context.Abort(); }
    }
}
