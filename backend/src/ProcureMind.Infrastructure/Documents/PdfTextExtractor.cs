using System.Text;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using UglyToad.PdfPig;

namespace ProcureMind.Infrastructure.Documents;

/// <summary>
/// Extracts plain text from PDF, text and image quotations. A PDF without a text
/// layer and every image are passed to the OCR fallback.
/// </summary>
public class PdfTextExtractor : IDocumentTextExtractor
{
    private readonly IDocumentOcr _ocr;

    public PdfTextExtractor(IDocumentOcr ocr)
    {
        _ocr = ocr;
    }

    public async Task<string> ExtractAsync(
        Stream content,
        string contentType,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var normalized = QuotationUploadRules.NormalizeContentType(contentType);

        if (normalized is "text/plain" or "text/markdown")
        {
            using var reader = new StreamReader(
                content,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true,
                leaveOpen: true);
            return (await reader.ReadToEndAsync(cancellationToken)).Trim();
        }

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();

        if (normalized is "image/png" or "image/jpeg")
        {
            return await _ocr.ExtractTextAsync(bytes, normalized, cancellationToken);
        }

        if (normalized != "application/pdf")
        {
            throw new AppException(
                "Only PDF, plain-text, Markdown, PNG or JPEG quotations can be read.",
                415);
        }

        try
        {
            using var pdf = PdfDocument.Open(bytes);
            var builder = new StringBuilder();

            foreach (var page in pdf.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                builder.AppendLine(page.Text);
            }

            var text = builder.ToString().Trim();
            if (text.Length >= 20)
            {
                return text;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new AppException($"Could not read the PDF: {exception.Message}", 422);
        }

        // No usable text layer: fall back to OCR on the original bytes.
        return await _ocr.ExtractTextAsync(bytes, "application/pdf", cancellationToken);
    }
}
