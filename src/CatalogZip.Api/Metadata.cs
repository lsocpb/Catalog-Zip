using Microsoft.EntityFrameworkCore;

namespace CatalogZip.Api;

public sealed class SessionRow
{
    public string Id { get; set; } = "";
    public long Expires { get; set; }
}

public sealed class ImportRow
{
    public string Id { get; set; } = "";
    public string SessionId { get; set; } = "";
    public long Created { get; set; }
    public long Expires { get; set; }
    public string CatalogueJson { get; set; } = "";
    public string FileName { get; set; } = "Shopify products.csv";
}

public sealed class JobRow
{
    public string Id { get; set; } = "";
    public string SessionId { get; set; } = "";
    public string ImportId { get; set; } = "";
    public string IpHash { get; set; } = "";
    public string Key { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string? PlanJson { get; set; }
    public string State { get; set; } = "queued";
    public string? ErrorCode { get; set; }
    public string? ResultJson { get; set; }
    public long Created { get; set; }
    public long Deadline { get; set; }
    public long? Finished { get; set; }
    public long? Expires { get; set; }
    public bool Deleted { get; set; }
    public bool CancelRequested { get; set; }
    public bool Purged { get; set; }
    public int SourceCount { get; set; }
    public int Processed { get; set; }
    public int Succeeded { get; set; }
    public long ReceivedBytes { get; set; }
    public long ReservedBytes { get; set; }
    public bool Active => State is "queued" or "downloading" or "packaging";
}

public sealed class Metadata(DbContextOptions<Metadata> options) : DbContext(options)
{
    public DbSet<SessionRow> Sessions => Set<SessionRow>();
    public DbSet<ImportRow> Imports => Set<ImportRow>();
    public DbSet<JobRow> Jobs => Set<JobRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<JobRow>().Ignore(row => row.Active);
        modelBuilder.Entity<JobRow>().HasIndex(row => new { row.SessionId, row.Key }).IsUnique();
        modelBuilder.Entity<JobRow>().HasIndex(row => row.State);
        modelBuilder.Entity<ImportRow>().HasIndex(row => row.SessionId);
    }
}
