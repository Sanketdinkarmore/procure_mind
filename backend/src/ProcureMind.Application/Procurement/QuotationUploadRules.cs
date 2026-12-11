namespace ProcureMind.Application.Procurement;

/// <summary>
/// Upload limits and content-type rules for vendor quotation files. Images and
/// scanned PDFs are supported through the OCR fallback.
/// </summary>
public static class QuotationUploadRules
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;

    private static readonly Dictionary<string, string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        ["application/pdf"] = ".pdf",
        ["text/plain"] = ".txt",
        ["text/markdown"] = ".md",
        ["image/png"] = ".png",
        ["image/jpeg"] = ".jpg"
    };

    public static string NormalizeContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return string.Empty;
        }

        var separator = contentType.IndexOf(';');
        var value = separator >= 0 ? contentType[..separator] : contentType;
        return value.Trim().ToLowerInvariant();
    }

    public static string ResolveContentType(string? declaredContentType, string fileName)
    {
        var normalized = NormalizeContentType(declaredContentType);
        if (Allowed.ContainsKey(normalized))
        {
            return normalized;
        }

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".pdf" => "application/pdf",
            ".txt" => "text/plain",
            ".md" => "text/markdown",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            _ => normalized
        };
    }

    public static bool IsAllowed(string contentType) => Allowed.ContainsKey(contentType);

    public static string ExtensionFor(string contentType) =>
        Allowed.TryGetValue(contentType, out var extension) ? extension : ".bin";
}
