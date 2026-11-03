using System.Text.Json;
using CatalogZip.Api;
using CatalogZip.Core.Downloads;
using CatalogZip.Core.Export;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.HttpOverrides;
using System.Net;

var builder = WebApplication.CreateBuilder(args);
var options = builder.Configuration.GetSection("CatalogZip").Get<ApiOptions>() ?? new ApiOptions();
options.Validate();
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
builder.Services.AddSingleton(options);
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddSingleton<PrivateFiles>();
builder.Services.AddDbContextFactory<Metadata>((services, db) => db.UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
{
    DataSource = services.GetRequiredService<PrivateFiles>().DatabasePath,
    Pooling = false,
    DefaultTimeout = 10,
}.ToString()));
builder.Services.AddSingleton<Lifecycle>();
builder.Services.AddSingleton<UploadReader>();
builder.Services.Configure<Microsoft.AspNetCore.Routing.RouteHandlerOptions>(routing => routing.ThrowOnBadRequest = true);
builder.Services.AddSingleton(_ => SafeHttpClient.Create());
builder.Services.AddSingleton<ImageDownloader>();
builder.Services.AddSingleton<ImportPreviews>();
builder.Services.AddSingleton<ArchivePreviewService>();
builder.Services.AddHostedService<PreviewShutdown>();
builder.Services.AddSingleton(services => new ExportService(services.GetRequiredService<ImageDownloader>(), options.Export));
builder.Services.AddHostedService<ExportWorker>();
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(Path.GetFullPath(options.DataRoot), "keys")));
builder.WebHost.ConfigureKestrel(server => server.Limits.MaxRequestBodySize = options.Export.MaximumInputBytes + 64 * 1024);
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(json => json.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)));

var app = builder.Build();
await app.Services.GetRequiredService<Lifecycle>().InitializeAsync();
if (!string.IsNullOrEmpty(options.TrustedProxy))
{
    var forwarded = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        ForwardLimit = 1,
    };
    forwarded.KnownProxies.Clear();
    forwarded.KnownIPNetworks.Clear();
    forwarded.KnownProxies.Add(IPAddress.Parse(options.TrustedProxy));
    app.UseForwardedHeaders(forwarded);
}
// A failed response transport is aborted, including in Development; never render exception pages.
app.UseExceptionHandler(handler => handler.Run(context => { context.Abort(); return Task.CompletedTask; }));
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    try
    {
        if (!context.Request.IsHttps) { throw new ApiException(400, "HTTPS_REQUIRED"); }
        if (context.Request.Method is not ("GET" or "HEAD" or "OPTIONS"))
        {
            if (context.Request.Headers.Origin.Count != 1 || context.Request.Headers.Origin != options.Origin
                || context.Request.Headers["X-CatalogZip-Request"] != "1") { throw new ApiException(403, "CSRF_REJECTED"); }
        }
        if (context.Request.Path.StartsWithSegments("/api") && context.Request.Path != "/api/session")
        {
            context.Items["session"] = await context.RequestServices.GetRequiredService<Lifecycle>().SessionAsync(context.Request.Cookies[ApiEndpoints.CookieName]);
        }
        await next(context);
    }
    catch (Exception exception) when (!context.Response.HasStarted && exception is not OutOfMemoryException)
    {
        if (context.RequestAborted.IsCancellationRequested) { context.Abort(); return; }
        var (status, code) = exception switch
        {
            ApiException failure => (failure.Status, failure.Code),
            BadHttpRequestException bad => (bad.StatusCode, bad.StatusCode == 413 ? "LIMIT_EXCEEDED" : "INVALID_REQUEST"),
            JsonException => (400, "INVALID_REQUEST"),
            OperationCanceledException => (499, "REQUEST_CANCELLED"),
            _ => (500, "INTERNAL_ERROR"),
        };
        if (status == 500) { ApiLog.RequestFailed(app.Logger, context.TraceIdentifier); }
        context.Response.Clear();
        context.Response.Headers.CacheControl = "no-store";
        await Results.Problem(statusCode: status, title: code, extensions: new Dictionary<string, object?> { ["code"] = code }).ExecuteAsync(context);
    }
});
app.UseStatusCodePages(async status =>
{
    var code = status.HttpContext.Response.StatusCode == 404 ? "NOT_FOUND" : "INVALID_REQUEST";
    await Results.Problem(statusCode: status.HttpContext.Response.StatusCode, title: code,
        extensions: new Dictionary<string, object?> { ["code"] = code }).ExecuteAsync(status.HttpContext);
});
app.MapCatalogZip();
app.MapGet("/health", () => Results.NoContent());
// Optional local production UI. --webroot points to the independently built web/dist.
// API misses must remain API errors; only known client routes receive the SPA.
if (Directory.Exists(app.Environment.WebRootPath))
{
    app.UseStaticFiles();
    foreach (var route in new[] { "/", "/export", "/help", "/imports/{id}", "/exports/{id}" })
    {
        app.MapGet(route, () => Results.File(Path.Combine(app.Environment.WebRootPath, "index.html"), "text/html"));
    }
}
await app.RunAsync();

public partial class Program;
