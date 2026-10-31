using CatalogZip.Api;

namespace CatalogZip.Api.Tests;

public sealed class StorageScanTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HTTP_admission_tolerates_worker_file_removal_during_scan(bool export)
    {
        using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var temporary = Path.Combine(app.Files.Workspace(Lifecycle.NewId()).FullName, "attempt.part");
        await File.WriteAllBytesAsync(temporary, new byte[41]);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var removed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Files.BeforeScanEntry = (path, directory) =>
        {
            if (!directory && path == temporary) { reached.TrySetResult(); removed.Task.GetAwaiter().GetResult(); }
        };
        using var body = new MultipartFormDataContent();
        body.Add(new StringContent(ApiFixture.Csv()), "file", "x.csv");
        var admission = export ? ApiFixture.StartAsync(client, ApiFixture.Selection(import)) : client.PostAsync("/api/imports", body);
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try { File.Delete(temporary); }
        finally { removed.SetResult(); }
        using var response = await admission;
        Assert.Equal(export ? System.Net.HttpStatusCode.Accepted : System.Net.HttpStatusCode.Created, response.StatusCode);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Scan_tolerates_file_metadata_and_directory_enumeration_races(bool deleteDirectory)
    {
        using var app = new ApiFixture { RunWorker = false };
        using var session = await app.SessionAsync();
        var files = app.Files;
        var work = files.Workspace(Lifecycle.NewId()).FullName;
        var disappearing = Path.Combine(work, "attempt.part");
        await File.WriteAllBytesAsync(disappearing, new byte[19]);
        var stable = Path.Combine(files.Root, "stable.bin");
        await File.WriteAllBytesAsync(stable, new byte[31]);
        var baseline = files.UsedBytes() - 19;
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var removed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        files.BeforeScanEntry = (path, directory) =>
        {
            if ((deleteDirectory && directory && path == work) || (!deleteDirectory && !directory && path == disappearing))
            {
                reached.SetResult();
                removed.Task.GetAwaiter().GetResult();
            }
        };
        var scan = Task.Run(files.UsedBytes);
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            if (deleteDirectory) { Directory.Delete(work, true); }
            else { File.Delete(disappearing); }
        }
        finally { removed.SetResult(); }
        Assert.Equal(baseline, await scan.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Scan_does_not_hide_permission_or_unexpected_IO_errors(bool permission)
    {
        using var app = new ApiFixture { RunWorker = false };
        using var session = await app.SessionAsync();
        app.Files.BeforeScanEntry = (_, _) =>
        {
            if (permission) { throw new UnauthorizedAccessException(); }
            throw new IOException("Controlled disk failure");
        };
        if (permission) { Assert.Throws<UnauthorizedAccessException>(() => app.Files.UsedBytes()); }
        else { Assert.Throws<IOException>(() => app.Files.UsedBytes()); }
    }
}
