namespace CatalogZip.Api;

// Only generated GUID directory names are ever accepted. The host account owns this root.
public sealed class PrivateFiles : IDisposable
{
    private readonly FileStream instanceLock;
    public string Root { get; }
    public string DatabasePath => Path.Combine(Root, "metadata.sqlite");
    // Deterministic test synchronization at the two filesystem race boundaries.
    internal Action<string, bool>? BeforeScanEntry { get; set; }

    public PrivateFiles(ApiOptions options, IWebHostEnvironment environment)
    {
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.DataRoot));
        var publicRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot")));
        var publicPrefix = Path.EndsInDirectorySeparator(publicRoot) ? publicRoot : publicRoot + Path.DirectorySeparatorChar;
        if (Root.Equals(publicRoot, StringComparison.OrdinalIgnoreCase) || Root.StartsWith(publicPrefix, StringComparison.OrdinalIgnoreCase))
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
        Directory.CreateDirectory(Path.Combine(Root, "previews"));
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
    public long UsedBytes()
    {
        long total = 0;
        var pending = new Stack<string>();
        pending.Push(Root);
        while (pending.TryPop(out var directory))
        {
            BeforeScanEntry?.Invoke(directory, true);
            try
            {
                // Enumerate each directory independently: a disappearing work directory
                // must not abandon the rest of the tree or discard bytes already counted.
                foreach (var path in Directory.EnumerateFileSystemEntries(directory))
                {
                    BeforeScanEntry?.Invoke(path, false);
                    try
                    {
                        var attributes = File.GetAttributes(path);
                        if ((attributes & FileAttributes.ReparsePoint) != 0) { throw new IOException("Unexpected storage link."); }
                        if ((attributes & FileAttributes.Directory) != 0) { pending.Push(path); }
                        else { total = checked(total + new FileInfo(path).Length); }
                    }
                    catch (FileNotFoundException) when (MayDisappear(path)) { }
                    catch (DirectoryNotFoundException) when (MayDisappear(path)) { }
                }
            }
            catch (FileNotFoundException) when (MayDisappear(directory)) { }
            catch (DirectoryNotFoundException) when (MayDisappear(directory)) { }
        }
        return total;
    }

    private bool MayDisappear(string path)
    {
        var relative = Path.GetRelativePath(Path.Combine(Root, "jobs"), path);
        var first = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        var previewRelative = Path.GetRelativePath(Path.Combine(Root, "previews"), path);
        var previewFirst = previewRelative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        return Guid.TryParseExact(first, "N", out _) || Guid.TryParseExact(previewFirst, "N", out _) || path == DatabasePath + "-wal" || path == DatabasePath + "-shm";
    }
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
    public string PreviewDirectory(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) { throw new InvalidOperationException("Invalid preview ID."); }
        return Path.Combine(Root, "previews", id);
    }
    public IEnumerable<string> PreviewDirectories() => Directory.EnumerateDirectories(Path.Combine(Root, "previews")).Select(Path.GetFileName)!;
    public bool RemovePreview(string id)
    {
        try { var path = PreviewDirectory(id); if (Directory.Exists(path)) { Directory.Delete(path, true); } return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
    public IEnumerable<string> JobDirectories() => Directory.EnumerateDirectories(Path.Combine(Root, "jobs")).Select(Path.GetFileName)!;
    public void Dispose() => instanceLock.Dispose();
}
