using System.Diagnostics;
using System.Text.Json;

namespace CatalogZip.Core.Tests;

public sealed class CliTests
{
    [Fact]
    public async Task Inspect_omits_private_URL_metadata_from_source_diagnostics_and_export_rejects_empty_selection_offline()
    {
        using var directory = new TestDirectory();
        var input = Path.Combine(directory.Path, "input.csv");
        await File.WriteAllTextAsync(input, "Handle,Title,Image Src\na,private title,http://example.test/secret?token=private");
        var preview = await Run("inspect", "--input", input);
        Assert.Equal(0, preview.ExitCode);
        Assert.DoesNotContain("http://", preview.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("private", preview.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("source_url", preview.Output, StringComparison.Ordinal);
        var export = await Run("export", "--input", input, "--output", Path.Combine(directory.Path, "output.zip"));
        Assert.Equal(3, export.ExitCode);
        using var summary = JsonDocument.Parse(export.Output);
        Assert.Equal("NO_EXPORTABLE_IMAGES", summary.RootElement.GetProperty("error_code").GetString());
        Assert.Equal(new[] { input }, Directory.GetFiles(directory.Path));
    }

    [Fact]
    public async Task Inspect_lists_all_products_marks_selection_and_does_not_print_source_urls()
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "fixtures", "variants.csv");
        var first = await Run("inspect", "--input", fixture);
        Assert.Equal(0, first.ExitCode);
        Assert.Empty(first.Error);
        Assert.DoesNotContain("https://", first.Output, StringComparison.Ordinal);
        using var all = JsonDocument.Parse(first.Output);
        var betaId = all.RootElement.GetProperty("products").EnumerateArray().Single(product => product.GetProperty("handle").GetString() == "beta").GetProperty("product_id").GetString()!;
        var selected = await Run("inspect", "--input", fixture, "--product-id", betaId);
        Assert.Equal(0, selected.ExitCode);
        using var json = JsonDocument.Parse(selected.Output);
        Assert.Equal(3, json.RootElement.GetProperty("catalogue_counts").GetProperty("product_count").GetInt32());
        Assert.Equal(1, json.RootElement.GetProperty("selected_counts").GetProperty("product_count").GetInt32());
        var products = json.RootElement.GetProperty("products").EnumerateArray().ToArray();
        Assert.Equal(3, products.Length);
        Assert.Single(products, product => product.GetProperty("selected").GetBoolean());
        Assert.False(products.Single(product => product.GetProperty("handle").GetString() == "no-image").GetProperty("has_images").GetBoolean());
    }

    [Fact]
    public async Task Plan_serializes_private_source_identity_and_exact_associations_without_guessing_file_type_or_overwriting()
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "fixtures", "variants.csv");
        var output = Path.Combine(Path.GetTempPath(), "catalogzip-plan-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var result = await Run("plan", "--input", fixture, "--output", output);
            Assert.Equal(0, result.ExitCode);
            Assert.Empty(result.Error);
            Assert.DoesNotContain("https://", result.Output, StringComparison.Ordinal);
            var bytes = await File.ReadAllBytesAsync(output);
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            Assert.Equal(1, root.GetProperty("schema_version").GetInt32());
            Assert.Contains(root.GetProperty("download_sources").EnumerateArray(), source => source.GetProperty("url").GetString() == "https://cdn.shopify.com/shared.jpg?v=1&width=200");
            var alpha = root.GetProperty("products").EnumerateArray().Single(product => product.GetProperty("handle").GetString() == "alpha");
            var first = alpha.GetProperty("images")[0];
            Assert.Equal("products/alpha/alpha_01", first.GetProperty("relative_path_stem").GetString());
            Assert.Equal(JsonValueKind.Null, first.GetProperty("extension").ValueKind);
            Assert.Equal(new[] { "gallery", "variant", "variant" }, first.GetProperty("associations").EnumerateArray().Select(association => association.GetProperty("association_type").GetString()));
            var repeated = await Run("plan", "--input", fixture, "--output", output);
            Assert.Equal(3, repeated.ExitCode);
            Assert.Contains("IO_ERROR", repeated.Error, StringComparison.Ordinal);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(output));
        }
        finally
        {
            File.Delete(output);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("export")]
    [InlineData("inspect --input")]
    [InlineData("inspect --input a --input b")]
    [InlineData("inspect --input a --output b")]
    [InlineData("plan --input a")]
    [InlineData("plan --input a --output b --unknown c")]
    public async Task Invalid_arguments_return_nonzero_and_usage(string arguments)
    {
        var result = await Run(arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("INVALID_ARGUMENT", result.Error, StringComparison.Ordinal);
        Assert.Contains("Usage:", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_input_and_invalid_csv_are_failures_and_do_not_create_a_plan()
    {
        var missing = await Run("inspect", "--input", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".csv"));
        Assert.Equal(3, missing.ExitCode);
        Assert.Contains("IO_ERROR", missing.Error, StringComparison.Ordinal);
        var output = Path.Combine(Path.GetTempPath(), "catalogzip-invalid-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var invalid = await Run("plan", "--input", Path.Combine(AppContext.BaseDirectory, "fixtures", "invalid-headers.csv"), "--output", output);
            Assert.Equal(2, invalid.ExitCode);
            Assert.Contains("INVALID_CSV", invalid.Error, StringComparison.Ordinal);
            Assert.False(File.Exists(output));
        }
        finally
        {
            File.Delete(output);
        }
    }

    private static async Task<CliResult> Run(params string[] arguments)
    {
        var frameworkDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        var configuration = frameworkDirectory.Parent!.Name;
        var cli = Path.Combine(FixtureFiles.RepositoryRoot, "tools", "CatalogZip.Cli", "bin", configuration, frameworkDirectory.Name, "CatalogZip.Cli.dll");
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(cli);
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start CLI.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            await process.WaitForExitAsync(timeout.Token);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }

        return new CliResult(process.ExitCode, await output, await error);
    }

    private sealed record CliResult(int ExitCode, string Output, string Error);
}
