using CatalogZip.Core.Planning;

namespace CatalogZip.Core.Tests;

public sealed class ImageUrlPolicyTests
{
    [Theory]
    [InlineData("https://cdn.shopify.com/image.jpg?v=1&width=2", null)]
    [InlineData("https://CDN.SHOPIFY.COM:443/no-extension?b=2&a=1", null)]
    [InlineData("not a URL", "INVALID_IMAGE_URL")]
    [InlineData("/relative.jpg", "INVALID_IMAGE_URL")]
    [InlineData("https://cdn.shopify.com/has space", "INVALID_IMAGE_URL")]
    [InlineData("https://cdn.shopify.com/%ZZ", "INVALID_IMAGE_URL")]
    [InlineData("https://cdn.shopify.com/%", "INVALID_IMAGE_URL")]
    [InlineData("https://cdn.shopify.com\\other", "INVALID_IMAGE_URL")]
    [InlineData("http://cdn.shopify.com/a", "UNSUPPORTED_SOURCE")]
    [InlineData("ftp://cdn.shopify.com/a", "UNSUPPORTED_SOURCE")]
    [InlineData("https://cdn.shopify.com:444/a", "UNSUPPORTED_SOURCE")]
    [InlineData("https://cdn.shopify.com.evil.test/a", "UNSUPPORTED_SOURCE")]
    [InlineData("https://cdn.shopify.com./a", "UNSUPPORTED_SOURCE")]
    [InlineData("https://127.0.0.1/a", "UNSUPPORTED_SOURCE")]
    [InlineData("https://[::1]/a", "UNSUPPORTED_SOURCE")]
    [InlineData("https://user:pass@cdn.shopify.com/a", "UNSUPPORTED_SOURCE")]
    [InlineData("https://@cdn.shopify.com/a", "UNSUPPORTED_SOURCE")]
    [InlineData("https://cdn.shopify.com/a?email=a@b", null)]
    [InlineData("https://cdn.shopify.com/a#fragment", "UNSUPPORTED_SOURCE")]
    [InlineData("https://cdn.shopify.com/a#", "UNSUPPORTED_SOURCE")]
    public void Syntax_and_allowlist_checks_are_local_and_explicit(string url, string? expectedCode)
    {
        Assert.Equal(expectedCode, ImageUrlPolicy.GetErrorCode(url));
    }
}
