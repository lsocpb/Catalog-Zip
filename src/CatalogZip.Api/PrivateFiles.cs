namespace CatalogZip.Api;

// Only generated GUID directory names are ever accepted. The host account owns this root.
public sealed class PrivateFiles : IDisposable
{
    private readonly FileStream instanceLock;
    public string Root { get; }
    public string DatabasePath => Path.Combine(Root, "metadata.sqlite");

    public PrivateFiles(ApiOptions options, IWebHostEnvironment environment)
    {
        Root = Path.GetFullPath(options.DataRoot);
        var publicRoot = Path.GetFullPath(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"));
        if (Root.Equals(publicRoot, StringComparison.OrdinalIgnoreCase) || Root.StartsWith(publicRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Storage must be private.");
        }
        Directory.CreateDirectory(Root);
        for (var current = new DirectoryInfo(Root); current is not null; current = current.Parent)
        {
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0) { throw new InvalidOperationException("Storage links are not supported."); }
        }
        if (!OperatingSystem.IsWindows()) { File.SetUnixFileMode(Root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
        instanceLock = new FileStream(Path.Combine(Root, ".instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        Directory.CreateDirectory(Path.Combine(Root, "jobs"));
    }

    public string JobDirectory(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) { throw new InvalidOperationException("Invalid internal artifact ID."); }
        return Path.Combine(Root, "jobs", id);
    }
    public string Archive(string id) => Path.Combine(JobDirectory(id), "result.zip");
    public DirectoryInfo Workspace(string id) => Directory.CreateDirectory(Path.Combine(JobDirectory(id), "work"));
    public bool Remove(string id)
    {
        try
        {
            var path = JobDirectory(id);
            if (Directory.Exists(path)) { Directory.Delete(path, true); }
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
    public long UsedBytes() => Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories).Sum(path => new FileInfo(path).Length);
    public void CleanWorkingFiles(string id)
    {
        var directory = JobDirectory(id);
        try
        {
            var work = Path.Combine(directory, "work");
            if (Directory.Exists(work)) { Directory.Delete(work, true); }
            if (!Directory.Exists(directory)) { return; }
            foreach (var path in Directory.EnumerateFiles(directory, ".catalogzip-*.tmp"))
            {
                if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(path)[12..], "N", out _)) { File.Delete(path); }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    public long FreeBytes() => new DriveInfo(Path.GetPathRoot(Root)!).AvailableFreeSpace;
    public IEnumerable<string> JobDirectories() => Directory.EnumerateDirectories(Path.Combine(Root, "jobs")).Select(Path.GetFileName)!;
    public void Dispose() => instanceLock.Dispose();
}
