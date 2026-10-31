using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CatalogZip.Core.Csv;
using CatalogZip.Core.Planning;

namespace CatalogZip.Cli;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    private static int Main(string[] args)
    {
        try
        {
            var arguments = CliArguments.Parse(args);
            using var input = File.OpenRead(arguments.Input);
            var catalogue = CsvCatalogueReader.Read(input);
            var plan = ExportPlanner.Create(catalogue, arguments.ProductIds.Count == 0 ? null : arguments.ProductIds);
            if (arguments.Command == "inspect")
            {
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    plan.ParsedRecordCount,
                    plan.IsPartialImport,
                    plan.CatalogueCounts,
                    plan.SelectedCounts,
                    Products = catalogue.Products.Select(product => new
                    {
                        ProductId = product.Id,
                        product.Handle,
                        Selected = plan.Products.Any(selected => selected.ProductId == product.Id),
                        product.HasImages,
                        ImageCount = product.Gallery.Select(image => image.Url).Concat(product.VariantAssociations.Select(association => association.Url)).Distinct(StringComparer.Ordinal).Count(),
                    }),
                    plan.Diagnostics,
                }, JsonOptions));
            }
            else
            {
                // CreateNew protects the input and any existing output, including through aliases.
                using var output = new FileStream(arguments.Output!, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                JsonSerializer.Serialize(output, plan, JsonOptions);
                output.Write(Encoding.UTF8.GetBytes("\n"));
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Plan written: {plan.SelectedCounts.ProductCount} selected products, {plan.SelectedCounts.UniqueDownloadSourceCount} unique sources, {plan.Diagnostics.Count} diagnostics. No images fetched."));
            }

            return 0;
        }
        catch (CatalogueInputException exception)
        {
            Console.Error.WriteLine($"{exception.Code}: {exception.Message}");
            return 2;
        }
        catch (ArgumentException exception)
        {
            Console.Error.WriteLine($"INVALID_ARGUMENT: {exception.Message}");
            Console.Error.WriteLine(CliArguments.Usage);
            return 2;
        }
        catch (IOException)
        {
            Console.Error.WriteLine("IO_ERROR: Cannot read input or create output. Check that input exists, output does not exist and its parent directory is writable.");
            return 3;
        }
        catch (UnauthorizedAccessException)
        {
            Console.Error.WriteLine("IO_ERROR: Access to input or output was denied.");
            return 3;
        }
    }
}
