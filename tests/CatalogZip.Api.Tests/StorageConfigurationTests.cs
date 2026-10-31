using CatalogZip.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogZip.Api.Tests;

public sealed class StorageConfigurationTests
{
    [Fact]
    public async Task Public_filesystem_root_does_not_allow_private_child_storage()
    {
        using var app = new ApiFixture { RunWorker = false };
        using var session = await app.SessionAsync();
        var environment = app.Services.GetRequiredService<IWebHostEnvironment>();
        var original = environment.WebRootPath;
        environment.WebRootPath = Path.GetPathRoot(app.Files.Root)!;
        try
        {
            Assert.Throws<InvalidOperationException>(() =>
            {
                using var files = new PrivateFiles(new ApiOptions { DataRoot = Path.Combine(app.Files.Root, "nested") }, environment);
            });
        }
        finally { environment.WebRootPath = original; }
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Public_root_and_children_are_rejected_with_trailing_separator(bool child)
    {
        using var app = new ApiFixture { RunWorker = false };
        using var session = await app.SessionAsync();
        var environment = app.Services.GetRequiredService<IWebHostEnvironment>();
        var original = environment.WebRootPath;
        var publicRoot = Path.Combine(app.Files.Root, "wwwroot");
        environment.WebRootPath = publicRoot + Path.DirectorySeparatorChar;
        try
        {
            Assert.Throws<InvalidOperationException>(() =>
            {
                using var files = new PrivateFiles(new ApiOptions { DataRoot = child ? Path.Combine(publicRoot, "nested") : publicRoot }, environment);
            });
        }
        finally { environment.WebRootPath = original; }
    }
}
