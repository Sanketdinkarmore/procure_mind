using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class QuotationUploadRulesTests
{
    [Fact]
    public void Resolves_pdf_content_type_from_extension_when_the_browser_sends_generic_octet_stream()
    {
        var contentType = QuotationUploadRules.ResolveContentType(
            "application/octet-stream",
            "vendor-quote.PDF");

        Assert.Equal("application/pdf", contentType);
        Assert.True(QuotationUploadRules.IsAllowed(contentType));
    }

    [Fact]
    public void Accepts_images_for_the_ocr_fallback()
    {
        var contentType = QuotationUploadRules.ResolveContentType("image/png", "quote.png");

        Assert.True(QuotationUploadRules.IsAllowed(contentType));
        Assert.Equal("image/png", contentType);
    }

    [Fact]
    public void Resolves_jpeg_from_a_jpg_extension()
    {
        var contentType = QuotationUploadRules.ResolveContentType("application/octet-stream", "scan.JPG");

        Assert.Equal("image/jpeg", contentType);
        Assert.True(QuotationUploadRules.IsAllowed(contentType));
    }

    [Fact]
    public void Rejects_unsupported_file_types()
    {
        var contentType = QuotationUploadRules.ResolveContentType("application/zip", "quote.zip");

        Assert.False(QuotationUploadRules.IsAllowed(contentType));
    }

    [Fact]
    public void Normalizes_content_type_parameters_and_casing()
    {
        Assert.Equal(
            "text/plain",
            QuotationUploadRules.NormalizeContentType("Text/Plain; charset=utf-8"));
    }
}
