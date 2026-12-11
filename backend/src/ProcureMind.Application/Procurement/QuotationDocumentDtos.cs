using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record QuotationExtractionItemDto(
    string Description,
    decimal? Quantity,
    decimal? UnitPrice,
    decimal? TaxRate,
    decimal? Discount,
    decimal? LineTotal,
    decimal? Confidence,
    string? Evidence);

public record QuotationExtractionDraftDto(
    string? VendorName,
    string? QuotationNumber,
    string? CurrencyCode,
    DateOnly? QuotationDate,
    DateOnly? ExpiryDate,
    IReadOnlyList<QuotationExtractionItemDto> Items,
    int? DeliveryDays,
    int? WarrantyMonths,
    string? PaymentTerms,
    decimal? Subtotal,
    decimal? TaxTotal,
    decimal? DiscountTotal,
    decimal? GrandTotal,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> TotalMismatches);

public record QuotationExtractionDto(
    Guid Id,
    Guid QuotationDocumentId,
    string Provider,
    string Model,
    string PromptVersion,
    QuotationExtractionStatus Status,
    string? ErrorMessage,
    decimal? Confidence,
    int? InputTokens,
    int? OutputTokens,
    int ProcessingDurationMs,
    DateTime CreatedAtUtc,
    QuotationExtractionDraftDto? Data);

public record QuotationDocumentDto(
    Guid Id,
    Guid QuotationId,
    string OriginalFileName,
    string ContentType,
    long FileSize,
    QuotationDocumentStatus Status,
    DateTime UploadedAtUtc,
    QuotationExtractionDto? LatestExtraction);

public record QuotationDocumentFile(Stream Content, string ContentType, string FileName);

public record AiExtractionResult(
    string RawJson,
    string Provider,
    string Model,
    int? InputTokens,
    int? OutputTokens,
    int ProcessingDurationMs);

/// <summary>
/// Sends extracted quotation text to an LLM and returns its raw JSON answer.
/// Implementations must not invent values; the parser handles validation.
/// </summary>
public interface IQuotationExtractionProvider
{
    Task<AiExtractionResult> ExtractQuotationAsync(
        string documentName,
        string documentText,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// OCR fallback for scanned PDFs and images. Returns the transcribed text.
/// </summary>
public interface IDocumentOcr
{
    Task<string> ExtractTextAsync(
        ReadOnlyMemory<byte> content,
        string contentType,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Turns an uploaded quotation file into plain text for extraction.
/// </summary>
public interface IDocumentTextExtractor
{
    Task<string> ExtractAsync(
        Stream content,
        string contentType,
        string fileName,
        CancellationToken cancellationToken = default);
}

public interface IQuotationDocumentService
{
    Task<QuotationDocumentDto> UploadAsync(
        Guid quotationId,
        Stream content,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuotationDocumentDto>> GetDocumentsAsync(
        Guid quotationId,
        CancellationToken cancellationToken = default);

    Task<QuotationDocumentFile> DownloadAsync(
        Guid quotationId,
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task<QuotationExtractionDto> ExtractAsync(
        Guid quotationId,
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task ApplyExtractionAsync(
        Guid quotationId,
        Guid documentId,
        ApplyQuotationExtractionRequest request,
        CancellationToken cancellationToken = default);
}
