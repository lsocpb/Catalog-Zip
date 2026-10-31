using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CatalogZip.Core;
using CatalogZip.Core.Export;
using CatalogZip.Core.Planning;
using Microsoft.EntityFrameworkCore;

namespace CatalogZip.Api;

// All short metadata and file-availability operations share this single-instance gate.
// No transaction or gate is held during outbound HTTP, packaging or response streaming.
public sealed class Lifecycle(IDbContextFactory<Metadata> factory, PrivateFiles files, ApiOptions options, TimeProvider clock) : IDisposable
{
    private readonly SemaphoreSlim gate = new(1);
    private readonly Dictionary<string, int> leases = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CancellationTokenSource> running = new(StringComparer.Ordinal);
    public long Now => clock.GetUtcNow().ToUnixTimeMilliseconds();
    public static string NewId() => Guid.NewGuid().ToString("N");
    public static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public static T Decode<T>(string json) => JsonSerializer.Deserialize<T>(json)!;
    public static string Encode<T>(T value) => JsonSerializer.Serialize(value);

    public async Task<T> LockedAsync<T>(Func<Metadata, Task<T>> action)
    {
        await gate.WaitAsync();
        try
        {
            await using var db = await factory.CreateDbContextAsync();
            return await action(db);
        }
        finally { gate.Release(); }
    }

    public Task InitializeAsync() => LockedAsync(async db =>
    {
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "PRAGMA user_version";
        var version = Convert.ToInt32(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
        if (version is not (0 or 1)) { throw new InvalidOperationException("Unsupported metadata schema version."); }
        if (version == 0)
        {
            // v1 is deliberately explicit: subsequent versions must supply a transactional upgrade.
            await db.Database.EnsureCreatedAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 1");
        }
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode = WAL");
        foreach (var job in await db.Jobs.Where(j => j.State == "downloading" || j.State == "packaging").ToListAsync())
        {
            Finish(job, job.CancelRequested ? "cancelled" : "failed", "JOB_INTERRUPTED");
        }
        await db.SaveChangesAsync();
        var completed = await db.Jobs.Where(j => !j.Deleted && (j.State == "completed" || j.State == "completed_with_errors") && j.Expires > Now).ToListAsync();
        foreach (var job in completed.Where(j => !File.Exists(files.Archive(j.Id))))
        {
            Finish(job, "failed", "ARTIFACT_MISSING");
        }
        var keep = completed.Where(j => j.State is "completed" or "completed_with_errors").Select(j => j.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in files.JobDirectories())
        {
            if (Guid.TryParseExact(id, "N", out _) && !keep.Contains(id)) { files.Remove(id); }
        }
        await db.SaveChangesAsync();
        return true;
    });

    public void Finish(JobRow job, string state, string? error)
    {
        job.State = state;
        job.ErrorCode = error;
        job.Finished = Now;
        job.Expires = Now + (long)options.ResultLifetime.TotalMilliseconds;
    }

    public Task<string> BootstrapAsync(string? token) => LockedAsync(async db =>
    {
        if (token is { Length: 64 } && await db.Sessions.AnyAsync(s => s.Id == Hash(token) && s.Expires > Now)) { return token; }
        if (await db.Sessions.CountAsync() >= options.MaxSessions) { throw new ApiException(429, "SESSION_LIMIT"); }
        var secret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        db.Sessions.Add(new SessionRow { Id = Hash(secret), Expires = Now + (long)options.SessionLifetime.TotalMilliseconds });
        await db.SaveChangesAsync();
        return secret;
    });

    public Task<string> SessionAsync(string? token) => LockedAsync(async db =>
    {
        if (token is not { Length: 64 }) { throw new ApiException(401, "SESSION_REQUIRED"); }
        var hash = Hash(token);
        if (!await db.Sessions.AnyAsync(s => s.Id == hash && s.Expires > Now)) { throw new ApiException(401, "SESSION_REQUIRED"); }
        return hash;
    });

    public Task<ImportRow> AddImportAsync(string session, Catalogue catalogue) => LockedAsync(async db =>
    {
        if (await db.Imports.CountAsync() >= options.MaxImports || await db.Imports.CountAsync(i => i.SessionId == session) >= options.ImportsPerSession)
        { throw new ApiException(429, "IMPORT_LIMIT"); }
        var json = Encode(catalogue);
        var reserved = await db.Jobs.Where(j => j.State == "queued" || j.State == "downloading" || j.State == "packaging").SumAsync(j => j.ReservedBytes);
        CheckStorage(reserved + Encoding.UTF8.GetByteCount(json) * 3L + 1024 * 1024);
        var row = new ImportRow { Id = NewId(), SessionId = session, Created = Now, Expires = Now + (long)options.ImportLifetime.TotalMilliseconds, CatalogueJson = json };
        db.Imports.Add(row);
        await db.SaveChangesAsync();
        return row;
    });

    public Task<ImportRow> ImportAsync(string session, string id) => LockedAsync(db => OwnedImportAsync(db, session, id));
    private async Task<ImportRow> OwnedImportAsync(Metadata db, string session, string id)
    {
        var row = await db.Imports.SingleOrDefaultAsync(i => i.Id == id && i.SessionId == session);
        if (row is null || (row.Expires <= Now && !await db.Jobs.AnyAsync(j => j.ImportId == id && (j.State == "queued" || j.State == "downloading" || j.State == "packaging"))))
        { throw ApiException.Missing(); }
        return row;
    }

    public Task<bool> DeleteImportAsync(string session, string id) => LockedAsync(async db =>
    {
        var row = await db.Imports.SingleOrDefaultAsync(i => i.Id == id && i.SessionId == session);
        if (row is null) { throw ApiException.Missing(); }
        if (await db.Jobs.AnyAsync(j => j.ImportId == id && (j.State == "queued" || j.State == "downloading" || j.State == "packaging")))
        { throw new ApiException(409, "IMPORT_IN_USE"); }
        db.Imports.Remove(row);
        await db.SaveChangesAsync();
        return true;
    });

    public Task<JobRow> EnqueueAsync(string session, string ip, string key, ExportRequest request, ExportService exporter) => LockedAsync(async db =>
    {
        if (!Guid.TryParseExact(key, "D", out var uuid)) { throw new ApiException(400, "INVALID_IDEMPOTENCY_KEY"); }
        key = uuid.ToString("D");
        if (request.ImportId is null || request.ProductIds is null || request.ProductIds.Any(string.IsNullOrWhiteSpace)) { throw new ApiException(400, "INVALID_SELECTION"); }
        var ids = request.ProductIds.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var fingerprint = Hash(Encode(new { request.ImportId, Ids = ids }));
        var replay = await db.Jobs.SingleOrDefaultAsync(j => j.SessionId == session && j.Key == key);
        if (replay is not null)
        {
            if (Unavailable(replay)) { throw ApiException.Missing(); }
            if (replay.Fingerprint != fingerprint) { throw new ApiException(409, "IDEMPOTENCY_CONFLICT"); }
            return replay;
        }
        // Admission, import retention, key and queue row commit together.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var import = await OwnedImportAsync(db, session, request.ImportId);
        ExportPlan plan;
        try { plan = ExportPlanner.Create(Decode<Catalogue>(import.CatalogueJson), ids); }
        catch (ArgumentException) { throw new ApiException(400, "INVALID_SELECTION"); }
        try { exporter.ValidatePlan(plan); }
        catch (ExportFailureException ex) { throw new ApiException(400, ex.Code); }
        if (await db.Jobs.AnyAsync(j => j.SessionId == session && (j.State == "queued" || j.State == "downloading" || j.State == "packaging")))
        { throw new ApiException(409, "ACTIVE_JOB"); }
        if (await db.Jobs.CountAsync(j => j.State == "queued") >= options.QueueCapacity) { throw new ApiException(429, "QUEUE_FULL"); }
        var hour = Now - (long)TimeSpan.FromHours(1).TotalMilliseconds;
        if (await db.Jobs.CountAsync(j => j.Created > hour && j.SessionId == session) >= options.StartsPerSessionHour
            || await db.Jobs.CountAsync(j => j.Created > hour && j.IpHash == ip) >= options.StartsPerIpHour
            || await db.Jobs.CountAsync(j => j.Created > hour) >= options.StartsGlobalHour) { throw new ApiException(429, "RATE_LIMITED"); }
        var planJson = Encode(plan);
        var reservation = options.JobReservation + Encoding.UTF8.GetByteCount(planJson) * 3L;
        CheckStorage(await db.Jobs.Where(j => j.State == "queued" || j.State == "downloading" || j.State == "packaging").SumAsync(j => j.ReservedBytes) + reservation);
        var job = new JobRow
        {
            Id = NewId(),
            SessionId = session,
            ImportId = import.Id,
            IpHash = ip,
            Key = key,
            Fingerprint = fingerprint,
            PlanJson = planJson,
            ReservedBytes = reservation,
            SourceCount = plan.DownloadSources.Count,
            Created = Now,
            Deadline = Now + (long)options.Export.MaximumDuration.TotalMilliseconds,
        };
        db.Jobs.Add(job);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return job;
    });

    private void CheckStorage(long reservation)
    {
        if (files.UsedBytes() + reservation > options.StorageBudgetBytes || files.FreeBytes() < reservation)
        { throw new ApiException(429, "STORAGE_LIMIT"); }
    }

    public bool Unavailable(JobRow job) => job.Deleted || job.Expires <= Now;
    private async Task<JobRow> OwnedJobAsync(Metadata db, string session, string id, bool allowDeleted = false)
    {
        var job = await db.Jobs.SingleOrDefaultAsync(j => j.Id == id && j.SessionId == session);
        if (job is null || (!allowDeleted && Unavailable(job))) { throw ApiException.Missing(); }
        return job;
    }
    public Task<JobRow> JobAsync(string session, string id) => LockedAsync(db => OwnedJobAsync(db, session, id));
    public Task<bool> CancelAsync(string session, string id, bool delete) => LockedAsync(async db =>
    {
        var job = await OwnedJobAsync(db, session, id, allowDeleted: true);
        if (delete) { job.Deleted = true; }
        if (job.Active)
        {
            job.CancelRequested = true;
            if (job.State == "queued") { Finish(job, "cancelled", "JOB_INTERRUPTED"); }
            if (running.TryGetValue(id, out var cancellation)) { cancellation.Cancel(); }
        }
        await db.SaveChangesAsync();
        return true;
    });

    public Task<JobRow?> ClaimAsync(CancellationTokenSource cancellation) => LockedAsync(async db =>
    {
        foreach (var job in await db.Jobs.Where(j => j.State == "queued").OrderBy(j => j.Created).ThenBy(j => j.Id).ToListAsync())
        {
            if (job.Deadline <= Now) { Finish(job, "failed", "LIMIT_EXCEEDED"); continue; }
            try { CheckStorage(options.JobReservation); }
            catch (ApiException) { Finish(job, "failed", "STORAGE_LIMIT"); continue; }
            job.State = "downloading";
            running.Add(job.Id, cancellation);
            await db.SaveChangesAsync();
            return job;
        }
        await db.SaveChangesAsync();
        return null;
    });

    public Task<bool> ProgressAsync(string id, ExportProgress progress) => LockedAsync(async db =>
    {
        var job = await db.Jobs.SingleAsync(j => j.Id == id);
        if (job.Active)
        {
            if (progress.Phase == "packaging") { job.State = "packaging"; }
            job.Processed = progress.ProcessedSources;
            job.Succeeded = progress.SuccessfulSources;
            job.ReceivedBytes = progress.ReceivedBytes;
            await db.SaveChangesAsync();
        }
        return true;
    });

    public Task<bool> CompleteAsync(string id, ExportResult result, bool stopping) => LockedAsync(async db =>
    {
        var job = await db.Jobs.SingleAsync(j => j.Id == id);
        running.Remove(id);
        job.Processed = result.ProcessedSourceCount;
        job.Succeeded = result.SuccessfulSourceCount;
        job.ReceivedBytes = result.ReceivedBytes;
        job.ResultJson = Encode(result);
        if (job.CancelRequested) { Finish(job, "cancelled", "JOB_INTERRUPTED"); }
        else if (stopping) { Finish(job, "failed", "JOB_INTERRUPTED"); }
        else if (job.Deadline <= Now) { Finish(job, "failed", "LIMIT_EXCEEDED"); }
        else
        {
            var state = result.Outcome switch { ExportOutcome.Completed => "completed", ExportOutcome.CompletedWithErrors => "completed_with_errors", _ => "failed" };
            if (state is "completed" or "completed_with_errors" && !File.Exists(files.Archive(id))) { state = "failed"; }
            Finish(job, state, state == "failed" ? result.ErrorCode ?? "ARTIFACT_MISSING" : null);
        }
        await db.SaveChangesAsync();
        return true;
    });

    public Task<DownloadLease> OpenDownloadAsync(string session, string id) => LockedAsync(async db =>
    {
        var job = await OwnedJobAsync(db, session, id);
        if (job.State is not ("completed" or "completed_with_errors")) { throw ApiException.Missing(); }
        if (leases.Values.Sum() >= options.MaxDownloadLeases) { throw new ApiException(429, "DOWNLOAD_LIMIT"); }
        FileStream stream;
        try { stream = new FileStream(files.Archive(id), FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan); }
        catch (FileNotFoundException) { throw ApiException.Missing(); }
        catch (DirectoryNotFoundException) { throw ApiException.Missing(); }
        leases[id] = leases.GetValueOrDefault(id) + 1;
        return new DownloadLease(stream, async () => await LockedAsync(_ =>
        {
            if (--leases[id] == 0) { leases.Remove(id); }
            return Task.FromResult(true);
        }));
    });

    public Task<bool> CleanupAsync() => LockedAsync(async db =>
    {
        var jobs = await db.Jobs.ToListAsync();
        var knownIds = jobs.Select(j => j.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in files.JobDirectories())
        {
            if (Guid.TryParseExact(id, "N", out _) && !knownIds.Contains(id)) { files.Remove(id); }
        }
        foreach (var job in jobs.Where(j => !j.Active)) { files.CleanWorkingFiles(job.Id); }
        foreach (var job in jobs.Where(j => j.State == "queued" && j.Deadline <= Now)) { Finish(job, "failed", "LIMIT_EXCEEDED"); }
        foreach (var job in jobs.Where(j => !j.Active && !j.Purged && (Unavailable(j) || j.State is "failed" or "cancelled")))
        {
            if (leases.ContainsKey(job.Id)) { continue; }
            if (!files.Remove(job.Id)) { continue; }
            job.PlanJson = null;
            job.Purged = true;
        }
        var retained = jobs.Where(j => j.Active).Select(j => j.ImportId).ToHashSet(StringComparer.Ordinal);
        foreach (var import in await db.Imports.Where(i => i.Expires <= Now).ToListAsync())
        {
            if (!retained.Contains(import.Id)) { db.Imports.Remove(import); }
        }
        var cutoff = Now - (long)options.MetadataLifetime.TotalMilliseconds;
        db.Jobs.RemoveRange(jobs.Where(j => !j.Active && j.Purged && j.Finished <= cutoff && !leases.ContainsKey(j.Id)));
        db.Sessions.RemoveRange(await db.Sessions.Where(s => s.Expires <= Now).ToListAsync());
        await db.SaveChangesAsync();
        return true;
    });
    public void Dispose() => gate.Dispose();
}

public sealed record ExportRequest(string? ImportId, string[]? ProductIds);

public sealed class DownloadLease(FileStream stream, Func<Task> release) : IAsyncDisposable
{
    private int disposed;
    public FileStream Stream { get; } = stream;
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) { return; }
        try { await Stream.DisposeAsync(); }
        finally { await release(); }
    }
}
