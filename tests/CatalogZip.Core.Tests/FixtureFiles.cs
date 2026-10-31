using CatalogZip.Core.Csv;

namespace CatalogZip.Core.Tests;

internal static class FixtureFiles
{
    public static string RepositoryRoot
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CatalogZip.slnx")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new InvalidOperationException("Cannot locate repository root.");
        }
    }

    public static string PrivateCsvPath => Path.Combine(RepositoryRoot, "tests", "fixtures", "private", "products_export.csv");

    public static Catalogue ReadSynthetic(string name)
    {
        using var input = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "fixtures", name));
        return CsvCatalogueReader.Read(input);
    }

    public static Catalogue ReadText(string csv, int maximumRecords = 10_000)
    {
        using var reader = new StringReader(csv);
        return CsvCatalogueReader.Read(reader, maximumRecords);
    }
}
