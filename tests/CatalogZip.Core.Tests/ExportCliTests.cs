using System.Net;
using System.Text.Json;
using CatalogZip.Cli;
using static CatalogZip.Core.Tests.DownloadTestSupport;

namespace CatalogZip.Core.Tests;

public sealed class ExportCliTests
{
    [Theory]
    [InlineData("completed", 0)]
    [InlineData("partial", 4)]
    [InlineData("failed", 3)]
    [InlineData("cancelled", 130)]
    public async Task Export_CLI_uses_real_flow_with_distinct_exit_codes_and_safe_summary(string scenario, int expectedCode)
    {
        using var directory = new TestDirectory();
        var input = Path.Combine(directory.Path, "input.csv");
        var output = Path.Combine(directory.Path, "result.zip");
        await File.WriteAllTextAsync(input, "Handle,Title,Image Src\na,private title,https://cdn.shopify.com/a?token=private\nb,,https://cdn.shopify.com/b");
        using var handler = new ResponseHandler((request, _) => Task.FromResult(
            scenario == "failed" || (scenario == "partial" && request.RequestUri!.AbsolutePath == "/b")
                ? Response([], status: HttpStatusCode.NotFound) : Response(Png)));
        using var client = Client(handler);
        using var cancellation = new CancellationTokenSource();
        if (scenario == "cancelled") { cancellation.Cancel(); }
        using var console = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        var code = await Program.RunExportAsync(CliArguments.Parse(["export", "--input", input, "--output", output]), client, console, cancellation.Token);
        Assert.Equal(expectedCode, code);
        var text = console.ToString();
        Assert.DoesNotContain("https://", text, StringComparison.Ordinal);
        Assert.DoesNotContain("private", text, StringComparison.Ordinal);
        using var summary = JsonDocument.Parse(text);
        Assert.Equal(scenario is "completed" or "partial", File.Exists(output));
        Assert.Equal(scenario == "partial" ? "completed_with_errors" : scenario, summary.RootElement.GetProperty("outcome").GetString());
    }

    [Fact]
    public void Export_arguments_preserve_selection_and_require_explicit_nonrepeated_overwrite()
    {
        var arguments = CliArguments.Parse(["export", "--overwrite", "--input", "input.csv", "--product-id", "p_1", "--output", "output.zip", "--product-id", "p_2"]);
        Assert.True(arguments.Overwrite);
        Assert.Equal(new[] { "p_1", "p_2" }, arguments.ProductIds);
        Assert.Throws<ArgumentException>(() => CliArguments.Parse(["export", "--input", "input.csv"]));
        Assert.Throws<ArgumentException>(() => CliArguments.Parse(["export", "--input", "input.csv", "--output", "output.zip", "--overwrite", "--overwrite"]));
        Assert.Throws<ArgumentException>(() => CliArguments.Parse(["plan", "--input", "input.csv", "--output", "output.json", "--overwrite"]));
    }
}
