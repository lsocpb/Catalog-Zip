using System.Text;
using CatalogZip.Core.Csv;

namespace CatalogZip.Core.Tests;

public sealed class CsvInputTests
{
    [Fact]
    public void Bom_aliases_quoted_commas_quotes_and_multiline_fields_preserve_logical_records()
    {
        var catalogue = FixtureFiles.ReadSynthetic("aliases-multiline.csv");
        var product = Assert.Single(catalogue.Products);
        Assert.Equal(4, catalogue.ParsedRecordCount);
        Assert.Equal("board", product.Handle);
        Assert.Equal("Board, \"Pro\"\nEdition", product.Title);
        Assert.Equal(["SKU-2"], product.Skus);
        Assert.Equal(1, Assert.Single(product.Gallery).SourceRecord);
        Assert.Equal(4, Assert.Single(product.VariantAssociations).SourceRecord);
        Assert.Empty(catalogue.Diagnostics);
    }

    [Theory]
    [InlineData("Handle", "Variant SKU", "Image Src", "Variant Image")]
    [InlineData("URL handle", "SKU", "Product image URL", "Variant image URL")]
    [InlineData(" hAnDlE ", " sKu ", " iMaGe SrC ", " VARIANT IMAGE URL ")]
    public void Only_explicit_aliases_are_matched_after_trimming_and_case_folding(string handle, string sku, string image, string variant)
    {
        var catalogue = FixtureFiles.ReadText($"{handle},Title,{sku},{image},Image Position,{variant}\r\n p ,Title, A ,https://cdn.shopify.com/g,1,https://cdn.shopify.com/v\r\n");
        var product = Assert.Single(catalogue.Products);
        Assert.Equal("p", product.Handle);
        Assert.Equal(["A"], product.Skus);
        Assert.Single(product.Gallery);
        Assert.Single(product.VariantAssociations);
    }

    [Theory]
    [InlineData("Handle,Variant Image\np,https://cdn.shopify.com/v", 0, 1)]
    [InlineData("Handle,Image Src\np,https://cdn.shopify.com/g", 1, 0)]
    public void Either_recognized_image_column_is_sufficient(string csv, int gallery, int variants)
    {
        var product = Assert.Single(FixtureFiles.ReadText(csv).Products);
        Assert.Equal(gallery, product.Gallery.Count);
        Assert.Equal(variants, product.VariantAssociations.Count);
    }

    [Fact]
    public void Blank_handles_are_skipped_and_ordinal_handles_are_not_merged()
    {
        var catalogue = FixtureFiles.ReadText("Handle,Title,Variant SKU,Image Src\n p ,,A,\n,orphan,B,https://cdn.shopify.com/orphan\np,First,,\np,Second,A,\nP,Upper,A,");
        Assert.Equal(2, catalogue.Products.Count);
        var product = Assert.Single(catalogue.Products, product => product.Handle == "p");
        Assert.Equal("First", product.Title);
        Assert.Equal(["A"], product.Skus);
        Assert.False(product.HasImages);
        Assert.True(catalogue.IsPartial);
        Assert.Contains(catalogue.Diagnostics, diagnostic => diagnostic.Code == "MISSING_HANDLE" && diagnostic.SourceRecord == 2 && diagnostic.ProductId is null);
        Assert.Contains(catalogue.Diagnostics, diagnostic => diagnostic.Code == "CONFLICTING_TITLE" && diagnostic.SourceRecord == 4);
        Assert.Equal(2, catalogue.Diagnostics.Count(diagnostic => diagnostic.Code == "NO_IMAGES"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Title,Image Src\np,https://cdn.shopify.com/a")]
    [InlineData("Handle,Images\np,https://cdn.shopify.com/a")]
    [InlineData("Handle,URL handle,Image Src\np,p,x")]
    [InlineData("Handle,Image Src,Product image URL\np,x,x")]
    [InlineData("Handle,Image Src,Title,title\np,x,t,t")]
    [InlineData("Handle,Image Src,SKU,Variant SKU\np,x,a,a")]
    [InlineData("Handle,Variant Image,Variant image URL\np,x,x")]
    [InlineData("Handle,Image Src,Image Position,Image Position\np,x,1,1")]
    [InlineData("Handle,Image Src\np")]
    [InlineData("Handle,Image Src\np,x,extra")]
    [InlineData("Handle,Image Src\np,\"unclosed")]
    [InlineData("Handle,Image Src\np,un\"quoted")]
    [InlineData("Handle,Image Src\np,\"closed\"garbage")]
    public void Invalid_input_is_rejected_with_a_safe_readable_error(string csv)
    {
        var error = Assert.Throws<CatalogueInputException>(() => FixtureFiles.ReadText(csv));
        Assert.Equal("INVALID_CSV", error.Code);
        Assert.NotEmpty(error.Message);
        Assert.DoesNotContain("https://", error.Message, StringComparison.Ordinal);
        Assert.Null(error.InnerException);
    }

    [Fact]
    public void Malformed_record_diagnostic_uses_data_record_index_not_physical_line()
    {
        var error = Assert.Throws<CatalogueInputException>(() => FixtureFiles.ReadText("Handle,Image Src,Title\np,,\"two\nlines\"\n\nq,\"secret?token=PRIVATE\"oops,title"));
        Assert.Equal(3, error.SourceRecord);
        Assert.Contains("data record 3", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("PRIVATE", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_records_consume_the_configurable_parsed_record_budget()
    {
        var catalogue = FixtureFiles.ReadText("Handle,Image Src\n\n,\np,", 3);
        Assert.Equal(3, catalogue.ParsedRecordCount);
        var error = Assert.Throws<CatalogueInputException>(() => FixtureFiles.ReadText("Handle,Image Src\n\n,\np,", 2));
        Assert.Equal("LIMIT_EXCEEDED", error.Code);
        Assert.Equal(3, error.SourceRecord);
    }

    [Fact]
    public void Header_only_is_a_valid_empty_catalogue_and_extra_columns_do_not_create_products()
    {
        Assert.Empty(FixtureFiles.ReadText("Handle,Image Src").Products);
        var catalogue = FixtureFiles.ReadText("Handle,Image Src,Ignored\n,,metadata");
        Assert.Empty(catalogue.Products);
        Assert.Equal("MISSING_HANDLE", Assert.Single(catalogue.Diagnostics).Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Utf8_with_or_without_bom_and_crlf_is_supported(bool bom)
    {
        var encoding = new UTF8Encoding(bom, true);
        using var input = new MemoryStream(encoding.GetPreamble().Concat(encoding.GetBytes("Handle,Title,Image Src\r\np,Żółć,\r\n")).ToArray());
        Assert.Equal("Żółć", Assert.Single(CsvCatalogueReader.Read(input).Products).Title);
        Assert.True(input.CanRead);
    }

    [Theory]
    [InlineData("utf16")]
    [InlineData("utf16-no-bom")]
    [InlineData("utf32")]
    [InlineData("invalid-utf8")]
    public void Unsupported_encodings_are_not_silently_replaced(string kind)
    {
        const string csv = "Handle,Image Src\np,";
        var bytes = kind switch
        {
            "utf16" => Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(csv)).ToArray(),
            "utf16-no-bom" => Encoding.Unicode.GetBytes(csv),
            "utf32" => Encoding.UTF32.GetPreamble().Concat(Encoding.UTF32.GetBytes(csv)).ToArray(),
            _ => Encoding.UTF8.GetBytes(csv).Concat(new byte[] { 0xFF }).ToArray(),
        };
        using var input = new MemoryStream(bytes);
        var error = Assert.Throws<CatalogueInputException>(() => CsvCatalogueReader.Read(input));
        Assert.Equal("UNSUPPORTED_ENCODING", error.Code);
    }

    [Fact]
    public void Duplicate_ignored_headers_are_allowed_and_a_bom_before_a_quoted_header_is_supported()
    {
        using var input = new MemoryStream(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("\"Handle\",Image Src,Ignored,Ignored\np,,one,two")).ToArray());
        var product = Assert.Single(CsvCatalogueReader.Read(input).Products);
        Assert.Equal("p", product.Handle);
        Assert.Null(product.Title);
        Assert.Empty(product.Skus);
    }

    [Fact]
    public void Malformed_header_reports_header_without_leaking_data()
    {
        var error = Assert.Throws<CatalogueInputException>(() => FixtureFiles.ReadText("Handle,\"secret\"oops\np,x"));
        Assert.Null(error.SourceRecord);
        Assert.Contains("header", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Synthetic_invalid_header_fixture_is_rejected()
    {
        Assert.Throws<CatalogueInputException>(() => FixtureFiles.ReadSynthetic("invalid-headers.csv"));
    }
}
