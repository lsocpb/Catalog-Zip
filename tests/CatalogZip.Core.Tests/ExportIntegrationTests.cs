using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using CatalogZip.Core.Downloads;
using CatalogZip.Core.Export;
using CatalogZip.Core.Planning;
using CsvHelper;
using static CatalogZip.Core.Tests.DownloadTestSupport;

namespace CatalogZip.Core.Tests;

public sealed class ExportIntegrationTests
{
    [Fact]
    public async Task Null_input_path_has_explicit_argument_validation()
    {
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var exporter = new ExportService(new ImageDownloader(client), Limits);
        var error = await Assert.ThrowsAsync<ArgumentNullException>(() => exporter.ExportAsync(null!, Path.Combine(directory.Path, "result.zip")));
        Assert.Equal("inputPath", error.ParamName);
        Assert.Equal(0, handler.Requests);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }
    [WindowsFact]
    public async Task Windows_extended_alias_cannot_replace_input()
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, MixedCsv);
        var before = await File.ReadAllBytesAsync(input);
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, @"\\?\" + input, overwrite: true);
        Assert.NotEqual(ExportOutcome.Completed, result.Outcome);
        Assert.Equal(before, await File.ReadAllBytesAsync(input));
        Assert.Equal(new[] { "input.csv" }, Directory.GetFiles(directory.Path).Select(Path.GetFileName));
    }

    [WindowsFact]
    public async Task Windows_directory_alias_cannot_replace_input()
    {
        using var directory = new TestDirectory();
        var actual = Directory.CreateDirectory(Path.Combine(directory.Path, "actual"));
        var alias = Path.Combine(directory.Path, "alias");
        MakeLink("/J", alias, actual.FullName);
        try
        {
            var input = Path.Combine(actual.FullName, "input.csv");
            await File.WriteAllTextAsync(input, MixedCsv);
            using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
            using var client = Client(handler);
            var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, Path.Combine(alias, "input.csv"), overwrite: true);
            Assert.NotEqual(ExportOutcome.Completed, result.Outcome);
            Assert.Equal(MixedCsv, await File.ReadAllTextAsync(input));
            Assert.Equal(MixedCsv, await File.ReadAllTextAsync(Path.Combine(alias, "input.csv")));
        }
        finally { Directory.Delete(alias); }
    }

    [WindowsFact]
    public void Windows_move_distinguishes_hardlink_from_directory_alias()
    {
        using var directory = new TestDirectory();
        var input = Path.Combine(directory.Path, "input.csv");
        var link = Path.Combine(directory.Path, "hard.csv");
        var source = Path.Combine(directory.Path, "new.tmp");
        File.WriteAllText(input, "original");
        MakeLink("/H", link, input);
        File.WriteAllText(link, "same identity");
        Assert.Equal("same identity", File.ReadAllText(input));
        File.WriteAllText(source, "replacement");
        File.Move(source, link, overwrite: true);
        Assert.Equal("same identity", File.ReadAllText(input));
        Assert.Equal("replacement", File.ReadAllText(link));
    }

    [WindowsFact]
    public void Windows_move_through_directory_and_case_alias_replaces_the_input_entry()
    {
        using var directory = new TestDirectory();
        var actual = Directory.CreateDirectory(Path.Combine(directory.Path, "actual"));
        var alias = Path.Combine(directory.Path, "alias");
        MakeLink("/J", alias, actual.FullName);
        try
        {
            var input = Path.Combine(actual.FullName, "input.csv");
            var output = Path.Combine(alias, "INPUT.CSV");
            var source = Path.Combine(actual.FullName, "new.tmp");
            File.WriteAllText(input, "original");
            Assert.Equal("original", File.ReadAllText(output));
            File.WriteAllText(output, "same identity");
            Assert.Equal("same identity", File.ReadAllText(input));
            File.WriteAllText(source, "replacement");
            File.Move(source, output, overwrite: true);
            Assert.Equal("replacement", File.ReadAllText(input));
            Assert.Equal("replacement", File.ReadAllText(output));
        }
        finally { Directory.Delete(alias); }
    }

    private static void MakeLink(string option, string link, string target)
    {
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe")
        {
            ArgumentList = { "/c", "mklink", option, link, target },
            UseShellExecute = false,
            CreateNoWindow = true,
        })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    [Fact]
    public async Task Missing_output_directory_is_rejected_before_downloads()
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, MixedCsv);
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var output = Path.Combine(directory.Path, "missing", "result.zip");
        var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, output);
        Assert.Equal("IO_ERROR", result.ErrorCode);
        Assert.Equal(0, handler.Requests);
        Assert.False(File.Exists(output));
    }

    private const string Shared = "https://cdn.shopify.com/shared?v=1&width=50";
    private const string Other = "https://cdn.shopify.com/other?v=2";
    private const string Missing = "https://cdn.shopify.com/missing?v=secret";
    private const string MixedCsv = """
        Handle,Title,Variant SKU,Image Src,Image Position,Variant Image
        alpha,"=SUM(1,2)",DUP,https://cdn.shopify.com/shared?v=1&width=50,2,https://cdn.shopify.com/shared?v=1&width=50
        alpha,,DUP,https://cdn.shopify.com/shared?v=1&width=50,1,https://cdn.shopify.com/other?v=2
        alpha,,,https://cdn.shopify.com/missing?v=secret,3,https://cdn.shopify.com/other?v=2
        alpha,,LAST,,,https://cdn.shopify.com/shared?v=1&width=50
        beta,Beta,B,https://cdn.shopify.com/shared?v=1&width=50,1,
        empty,Empty,NO,,,
        """;

    [Fact]
    public async Task Offline_E2E_preserves_bytes_hashes_exact_associations_deduplication_gaps_and_no_image()
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, MixedCsv);
        var output = Path.Combine(directory.Path, "result.zip");
        var calls = new System.Collections.Concurrent.ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        using var handler = new ResponseHandler((request, _) =>
        {
            var url = request.RequestUri!.OriginalString;
            calls.AddOrUpdate(url, 1, (_, count) => count + 1);
            return Task.FromResult(url == Shared ? Response(Jpeg, "image/jpeg") : url == Other ? Response(Webp, "image/webp") : Response("missing"u8.ToArray(), "text/plain", HttpStatusCode.NotFound));
        });
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, output);
        Assert.Equal(ExportOutcome.CompletedWithErrors, result.Outcome);
        Assert.Equal(3, result.SourceCount);
        Assert.Equal(2, result.SuccessfulSourceCount);
        Assert.Equal(1, result.FailedSourceCount);
        Assert.Equal(3, result.ArchiveImageCount);
        Assert.Equal(7, result.ManifestAssociationCount);
        Assert.Equal(8, result.ManifestRecordCount);
        Assert.Equal(3, handler.Requests);
        Assert.All(calls.Values, count => Assert.Equal(1, count));
        Assert.Empty(result.CleanupErrors);
        using var archive = ZipFile.OpenRead(output);
        Assert.Equal(new[] { "products/alpha/alpha_01.jpg", "products/alpha/alpha_03.webp", "products/beta/beta_01.jpg", "manifest.csv", "errors.csv", "README.txt" }, archive.Entries.Select(entry => entry.FullName));
        Assert.Equal(Jpeg, await ReadEntry(archive, "products/alpha/alpha_01.jpg"));
        Assert.Equal(Webp, await ReadEntry(archive, "products/alpha/alpha_03.webp"));
        Assert.Equal(Jpeg, await ReadEntry(archive, "products/beta/beta_01.jpg"));
        var manifest = await ReadCsv(archive, "manifest.csv");
        Assert.Equal(new[] { "product_id", "handle", "title", "sku", "association_type", "source_record", "image_position", "source_url", "archive_path", "status", "error_code", "bytes", "sha256" }, manifest.Headers);
        Assert.Equal(8, manifest.Rows.Count);
        var alpha = manifest.Rows.Where(row => row["handle"] == "alpha").ToArray();
        Assert.Equal(new[] { "gallery:1:", "variant:1:DUP", "variant:4:LAST", "gallery:3:", "variant:2:DUP", "variant:3:" }, alpha.Select(row => $"{row["association_type"]}:{row["source_record"]}:{row["sku"]}"));
        Assert.Equal("1", alpha[0]["image_position"]);
        Assert.All(alpha.Where(row => row["association_type"] == "variant"), row => Assert.Empty(row["image_position"]));
        Assert.All(alpha, row => Assert.Equal("'=SUM(1,2)", row["title"]));
        foreach (var row in manifest.Rows.Where(row => row["status"] == "downloaded"))
        {
            var bytes = await ReadEntry(archive, row["archive_path"]);
            Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), row["bytes"]);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), row["sha256"]);
            Assert.Empty(row["error_code"]);
        }

        var failed = Assert.Single(manifest.Rows, row => row["status"] == "failed");
        Assert.Equal(Missing, failed["source_url"]);
        Assert.Equal("HTTP_ERROR", failed["error_code"]);
        Assert.Empty(failed["archive_path"]);
        Assert.Empty(failed["bytes"]);
        Assert.Empty(failed["sha256"]);
        var empty = Assert.Single(manifest.Rows, row => row["status"] == "no_image");
        Assert.Equal("NO_IMAGES", empty["error_code"]);
        foreach (var column in new[] { "sku", "association_type", "source_record", "image_position", "source_url", "archive_path", "bytes", "sha256" })
        {
            Assert.Empty(empty[column]);
        }

        var errors = await ReadCsv(archive, "errors.csv");
        Assert.Equal(new[] { "severity", "code", "product_id", "source_record", "source_url", "message" }, errors.Headers);
        Assert.Contains(errors.Rows, row => row["code"] == "HTTP_ERROR" && row["source_url"] == Missing && row["severity"] == "error");
        Assert.Contains(errors.Rows, row => row["code"] == "CONFLICTING_IMAGE_POSITION" && row["source_url"] == Shared && row["severity"] == "warning");
        Assert.Contains(errors.Rows, row => row["code"] == "NO_IMAGES");
        var readme = System.Text.Encoding.UTF8.GetString(await ReadEntry(archive, "README.txt"));
        Assert.Contains("Archive image files (including cross-product copies): 3", readme, StringComparison.Ordinal);
        Assert.Contains("Manifest image associations (including failures): 7", readme, StringComparison.Ordinal);
        Assert.Contains("apostrophe", readme, StringComparison.Ordinal);
        Assert.Equal(new[] { "input.csv", "result.zip" }, Directory.GetFiles(directory.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task All_success_means_completed_even_with_no_image_warning_and_import_warning()
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, "Handle,Image Src,Image Position\na,https://cdn.shopify.com/a,1\nempty,,\n,https://cdn.shopify.com/skipped,1");
        var output = Path.Combine(directory.Path, "result.zip");
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, output);
        Assert.Equal(ExportOutcome.Completed, result.Outcome);
        Assert.Equal(1, result.ArchiveImageCount);
        Assert.Equal(1, result.ManifestAssociationCount);
        Assert.Equal(2, result.ManifestRecordCount);
        using var zip = ZipFile.OpenRead(output);
        var errors = await ReadCsv(zip, "errors.csv");
        Assert.Contains(errors.Rows, row => row["code"] == "MISSING_HANDLE" && row["product_id"] == "");
    }

    [Fact]
    public async Task Total_failure_has_safe_diagnostics_and_no_archive_or_leftovers()
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, MixedCsv);
        var output = Path.Combine(directory.Path, "result.zip");
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response([], status: HttpStatusCode.NotFound)));
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, output);
        Assert.Equal(ExportOutcome.Failed, result.Outcome);
        Assert.Equal("NO_IMAGES_DOWNLOADED", result.ErrorCode);
        Assert.Equal(3, result.SourceErrorCounts["HTTP_ERROR"]);
        Assert.Equal(0, result.ArchiveImageCount);
        Assert.False(File.Exists(output));
        Assert.Equal(new[] { input }, Directory.GetFiles(directory.Path));
        Assert.DoesNotContain("https://", System.Text.Json.JsonSerializer.Serialize(result), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Handle,Image Src\nempty,")]
    [InlineData("Handle,Image Src\nblocked,http://evil.test/image")]
    public async Task Selection_without_permitted_sources_is_rejected_before_download(string csv)
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, csv);
        using var handler = new ResponseHandler((_, _) => throw new InvalidOperationException("No transport expected."));
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, Path.Combine(directory.Path, "result.zip"));
        Assert.Equal("NO_EXPORTABLE_IMAGES", result.ErrorCode);
        Assert.Equal(0, handler.Requests);
        Assert.Equal(new[] { input }, Directory.GetFiles(directory.Path));
    }

    [Theory]
    [InlineData("input")]
    [InlineData("records")]
    [InlineData("products")]
    [InlineData("sources")]
    [InlineData("entries")]
    public async Task Known_limits_are_enforced_before_any_download(string kind)
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, MixedCsv);
        var limits = kind switch
        {
            "input" => Limits with { MaximumInputBytes = 10 },
            "records" => Limits with { MaximumRecords = 2 },
            "products" => Limits with { MaximumProducts = 1 },
            "sources" => Limits with { MaximumSources = 1 },
            _ => Limits with { MaximumArchiveImages = 2 },
        };
        using var handler = new ResponseHandler((_, _) => throw new InvalidOperationException("No transport expected."));
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), limits).ExportAsync(input, Path.Combine(directory.Path, "result.zip"));
        Assert.Equal("LIMIT_EXCEEDED", result.ErrorCode);
        Assert.Equal(0, handler.Requests);
        Assert.Equal(new[] { input }, Directory.GetFiles(directory.Path));
    }

    [Fact]
    public async Task Archive_budget_counts_product_copies_and_not_manifest_associations()
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, "Handle,Image Src,Variant Image\na,https://cdn.shopify.com/shared,https://cdn.shopify.com/shared\nb,https://cdn.shopify.com/shared,");
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var output = Path.Combine(directory.Path, "result.zip");
        var failed = await new ExportService(new ImageDownloader(client), Limits with { MaximumArchiveBytes = Png.Length * 2 - 1 }).ExportAsync(input, output);
        Assert.Equal("LIMIT_EXCEEDED", failed.ErrorCode);
        Assert.Equal(Png.Length, failed.ReceivedBytes);
        Assert.Equal(1, handler.Requests);
        Assert.Equal(new[] { input }, Directory.GetFiles(directory.Path));
        var success = await new ExportService(new ImageDownloader(client), Limits with { MaximumArchiveBytes = Png.Length * 2 }).ExportAsync(input, output);
        Assert.Equal(ExportOutcome.Completed, success.Outcome);
        Assert.Equal(2, success.ArchiveImageCount);
        Assert.Equal(3, success.ManifestAssociationCount);
    }

    [Fact]
    public async Task Report_expansion_is_bounded_even_when_many_variants_share_one_image()
    {
        using var directory = new TestDirectory();
        var csv = "Handle,Title,Variant Image\na," + new string('x', 300) + ",https://cdn.shopify.com/shared\n"
            + string.Join('\n', Enumerable.Repeat("a,,https://cdn.shopify.com/shared", 10));
        var input = await WriteCsv(directory, csv);
        var output = Path.Combine(directory.Path, "result.zip");
        var workspace = Path.Combine(directory.Path, "work");
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), Limits with { MaximumInputBytes = 2000, MaximumReportBytes = 2000 }, null,
            () => Directory.CreateDirectory(workspace)).ExportAsync(input, output);
        Assert.Equal("LIMIT_EXCEEDED", result.ErrorCode);
        Assert.Equal(1, handler.Requests);
        Assert.Equal(Png.Length, result.ReceivedBytes);
        Assert.Equal(new[] { input }, Directory.GetFiles(directory.Path));
        Assert.Empty(Directory.GetDirectories(directory.Path));
    }

    [Fact]
    public async Task Subset_reports_include_only_selected_product_diagnostics_plus_global_import_diagnostics()
    {
        using var directory = new TestDirectory();
        var csv = "Handle,Image Src,Image Position\na,https://cdn.shopify.com/a,\nb,http://bad.test/b,1\nempty,,\n,https://cdn.shopify.com/skipped,1";
        var catalogue = FixtureFiles.ReadText(csv);
        var selected = catalogue.Products.Single(product => product.Handle == "a");
        var input = await WriteCsv(directory, csv);
        var output = Path.Combine(directory.Path, "result.zip");
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, output, [selected.Id]);
        Assert.Equal(ExportOutcome.Completed, result.Outcome);
        using var archive = ZipFile.OpenRead(output);
        var errors = await ReadCsv(archive, "errors.csv");
        Assert.All(errors.Rows, row => Assert.True(row["product_id"] is "" || row["product_id"] == selected.Id));
        Assert.Equal(new[] { "MISSING_IMAGE_POSITION", "MISSING_HANDLE" }, errors.Rows.Select(row => row["code"]));
        Assert.Equal("https://cdn.shopify.com/a", errors.Rows[0]["source_url"]);
    }

    [Fact]
    public async Task Two_blocked_urls_on_one_record_keep_exact_source_identity_and_reserved_indices()
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, "Handle,Image Src,Image Position,Variant Image\na,http://bad.test/gallery,1,not-a-url\na,https://cdn.shopify.com/a,2,");
        var output = Path.Combine(directory.Path, "result.zip");
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, output);
        Assert.Equal(ExportOutcome.CompletedWithErrors, result.Outcome);
        Assert.Equal(1, handler.Requests);
        using var archive = ZipFile.OpenRead(output);
        Assert.NotNull(archive.GetEntry("products/a/a_02.png"));
        var errors = await ReadCsv(archive, "errors.csv");
        Assert.Equal(2, errors.Rows.Count);
        Assert.Contains(errors.Rows, row => row["code"] == "UNSUPPORTED_SOURCE" && row["source_url"] == "http://bad.test/gallery" && row["source_record"] == "1");
        Assert.Contains(errors.Rows, row => row["code"] == "INVALID_IMAGE_URL" && row["source_url"] == "not-a-url" && row["source_record"] == "1");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Existing_output_is_preserved_on_cancellation_including_with_overwrite(bool overwrite)
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, "Handle,Image Src\na,https://cdn.shopify.com/a");
        var output = Path.Combine(directory.Path, "result.zip");
        var previous = "prior user file"u8.ToArray();
        await File.WriteAllBytesAsync(output, previous);
        using var cancellation = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var workingPath = Path.Combine(directory.Path, "work");
        using var handler = new ResponseHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new ObservedBlockingStream(() =>
            {
                Assert.Single(Directory.GetFiles(workingPath, "*.part"));
                entered.TrySetResult();
            }))
            };
            response.Content.Headers.ContentType = new("image/png");
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        var running = new ExportService(new ImageDownloader(client), Limits, null, () => Directory.CreateDirectory(workingPath))
            .ExportAsync(input, output, overwrite: overwrite, cancellationToken: cancellation.Token);
        if (overwrite)
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            cancellation.Cancel();
        }

        var result = await running;
        Assert.Equal(overwrite ? ExportOutcome.Cancelled : ExportOutcome.Failed, result.Outcome);
        Assert.Equal(overwrite ? "JOB_INTERRUPTED" : "OUTPUT_EXISTS", result.ErrorCode);
        Assert.Equal(previous, await File.ReadAllBytesAsync(output));
        Assert.Equal(2, Directory.GetFiles(directory.Path).Length);
        Assert.False(Directory.Exists(workingPath));
    }

    [Fact]
    public async Task Publication_race_does_not_overwrite_an_output_created_during_download()
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, "Handle,Image Src\na,https://cdn.shopify.com/a");
        var output = Path.Combine(directory.Path, "result.zip");
        using var handler = new ResponseHandler(async (_, token) => { await File.WriteAllTextAsync(output, "keep me", token); return Response(Png); });
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, output);
        Assert.Equal(ExportOutcome.Failed, result.Outcome);
        Assert.Equal("IO_ERROR", result.ErrorCode);
        Assert.Equal("keep me", await File.ReadAllTextAsync(output));
        Assert.Equal(2, Directory.GetFiles(directory.Path).Length);
    }

    [Theory]
    [InlineData("cancel", "JOB_INTERRUPTED")]
    [InlineData("deadline", "LIMIT_EXCEEDED")]
    [InlineData("deadline_close", "LIMIT_EXCEEDED")]
    [InlineData("disk", "IO_ERROR")]
    public async Task Packaging_interruption_removes_partial_archive_and_work_files_and_preserves_prior_output(string scenario, string expectedCode)
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, "Handle,Image Src\na,https://cdn.shopify.com/a");
        var output = Path.Combine(directory.Path, "result.zip");
        await File.WriteAllTextAsync(output, "previous archive");
        var workspace = Path.Combine(directory.Path, "work");
        using var cancellation = new CancellationTokenSource();
        var time = new TestTimeProvider();
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var service = new ExportService(new ImageDownloader(client), Limits, time,
            () => Directory.CreateDirectory(workspace),
            path => new InterruptedWriteStream(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous), () =>
            {
                if (scenario == "cancel") { cancellation.Cancel(); }
                else if (scenario.StartsWith("deadline", StringComparison.Ordinal)) { time.Advance(TimeSpan.FromMinutes(11)); }
                else { throw new IOException("Controlled disk failure."); }
            }, buffer => scenario != "deadline_close" || buffer.Span.StartsWith(new byte[] { 0x50, 0x4b, 0x01, 0x02 })));
        var result = await service.ExportAsync(input, output, overwrite: true, cancellationToken: cancellation.Token);
        Assert.Equal(scenario == "cancel" ? ExportOutcome.Cancelled : ExportOutcome.Failed, result.Outcome);
        Assert.Equal(expectedCode, result.ErrorCode);
        Assert.Equal("previous archive", await File.ReadAllTextAsync(output));
        Assert.Equal(2, Directory.GetFiles(directory.Path).Length);
        Assert.Empty(Directory.GetDirectories(directory.Path));
        Assert.Empty(result.CleanupErrors);
    }

    [Fact]
    public async Task Explicit_overwrite_replaces_output_only_after_success()
    {
        using var directory = new TestDirectory();
        var input = await WriteCsv(directory, "Handle,Image Src\na,https://cdn.shopify.com/a");
        var output = Path.Combine(directory.Path, "result.zip");
        await File.WriteAllTextAsync(output, "old file");
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var service = new ExportService(new ImageDownloader(client), Limits);
        var result = await service.ExportAsync(input, output, overwrite: true);
        Assert.Equal(ExportOutcome.Completed, result.Outcome);
        using var archive = ZipFile.OpenRead(output);
        Assert.Equal(Png, await ReadEntry(archive, "products/a/a_01.png"));
        var unchangedInput = await File.ReadAllBytesAsync(input);
        Assert.Equal("INVALID_ARGUMENT", (await service.ExportAsync(input, input, overwrite: true)).ErrorCode);
        Assert.Equal(unchangedInput, await File.ReadAllBytesAsync(input));
    }

    [Fact]
    public async Task Unsafe_and_colliding_handles_use_exact_planner_paths_with_quoted_multiline_CSV()
    {
        using var directory = new TestDirectory();
        var handles = new[] { "../escape", "A/B", "A?B", "CON", new string('x', 110) };
        var csv = "Handle,Title,Variant SKU,Image Src,Image Position,Variant Image\n" + string.Join('\n', handles.Select(handle =>
            $"{handle},\"Title, \"\"quoted\"\"\nnext line\",+SKU,https://cdn.shopify.com/shared,1,https://cdn.shopify.com/shared"));
        var input = await WriteCsv(directory, csv);
        var plan = ExportPlanner.Create(FixtureFiles.ReadText(csv));
        var output = Path.Combine(directory.Path, "result.zip");
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png)));
        using var client = Client(handler);
        var result = await new ExportService(new ImageDownloader(client), Limits).ExportAsync(input, output);
        Assert.Equal(ExportOutcome.Completed, result.Outcome);
        Assert.Equal(1, handler.Requests);
        using var archive = ZipFile.OpenRead(output);
        Assert.Equal(plan.Products.SelectMany(product => product.Images.Select(image => image.RelativePathStem + ".png")),
            archive.Entries.Where(entry => entry.FullName.StartsWith("products/", StringComparison.Ordinal)).Select(entry => entry.FullName));
        var manifest = await ReadCsv(archive, "manifest.csv");
        Assert.Equal(handles.Length * 2, manifest.Rows.Count);
        Assert.All(manifest.Rows, row => Assert.Equal("Title, \"quoted\"\nnext line", row["title"]));
        Assert.All(manifest.Rows.Where(row => row["association_type"] == "variant"), row => Assert.Equal("'+SKU", row["sku"]));
    }

    [Theory]
    [InlineData("=1", "'=1")]
    [InlineData(" +1", "' +1")]
    [InlineData("\t-1", "'\t-1")]
    [InlineData("\r\n@cmd", "'\r\n@cmd")]
    [InlineData("\u0001=cmd", "'\u0001=cmd")]
    [InlineData("\ufeff=cmd", "'\ufeff=cmd")]
    [InlineData("'text", "''text")]
    [InlineData("safe", "safe")]
    public void Spreadsheet_protection_handles_whitespace_controls_and_is_reversible(string original, string protectedValue)
    {
        Assert.Equal(protectedValue, ArchiveReports.Protect(original));
    }

    private static async Task<string> WriteCsv(TestDirectory directory, string contents)
    {
        var path = Path.Combine(directory.Path, "input.csv");
        await File.WriteAllTextAsync(path, contents);
        return path;
    }

    internal static async Task<byte[]> ReadEntry(ZipArchive zip, string path)
    {
        await using var stream = await zip.GetEntry(path)!.OpenAsync();
        using var bytes = new MemoryStream();
        await stream.CopyToAsync(bytes);
        return bytes.ToArray();
    }

    internal static async Task<(string[] Headers, List<Dictionary<string, string>> Rows)> ReadCsv(ZipArchive zip, string name)
    {
        using var text = new StringReader(System.Text.Encoding.UTF8.GetString(await ReadEntry(zip, name)));
        using var reader = CsvReader.Create(text, new CsvReaderOptions { HasHeader = false });
        var rows = new List<Dictionary<string, string>>();
        Assert.True(reader.Read());
        var headers = Enumerable.Range(0, reader.FieldCount).Select(reader.GetString).ToArray();
        while (reader.Read())
        {
            Assert.Equal(headers.Length, reader.FieldCount);
            rows.Add(headers.Select((header, index) => (header, value: reader.GetString(index))).ToDictionary(pair => pair.header, pair => pair.value, StringComparer.Ordinal));
        }

        return (headers, rows);
    }

    private sealed class ObservedBlockingStream(Action entered) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            entered();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class InterruptedWriteStream(Stream inner, Action interrupt, Func<ReadOnlyMemory<byte>, bool>? when = null) : Stream
    {
        private bool interrupted;
        public override bool CanRead => false;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => true;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await inner.WriteAsync(buffer, cancellationToken);
            if (!interrupted && (when is null || when(buffer)))
            {
                interrupted = true;
                interrupt();
            }
        }

        public override void Flush() => inner.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new InvalidOperationException("ZIP payload writes must be asynchronous.");
        public override async ValueTask DisposeAsync()
        {
            await inner.DisposeAsync();
            await base.DisposeAsync();
            GC.SuppressFinalize(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { inner.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
