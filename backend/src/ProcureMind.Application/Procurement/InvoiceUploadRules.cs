namespace ProcureMind.Application.Procurement;

/// <summary>
/// File rules for invoice uploads. They match vendor-quotation uploads, so finance
/// and procurement accept the same formats (including scans through OCR).
/// </summary>
public static class InvoiceUploadRules
{
    public const long MaxFileSizeBytes = QuotationUploadRules.MaxFileSizeBytes;

    public static string ResolveContentType(string? declared, string fileName) =>
        QuotationUploadRules.ResolveContentType(declared, fileName);

    public static bool IsAllowed(string contentType) => QuotationUploadRules.IsAllowed(contentType);

    public static string ExtensionFor(string contentType) =>
        QuotationUploadRules.ExtensionFor(contentType);

    public const string AllowedDescription = "PDF, TXT, Markdown, PNG or JPEG";
}
