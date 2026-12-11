using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class QuotationExtraction : EntityBase
{
    public Guid QuotationId { get; set; }

    public Guid QuotationDocumentId { get; set; }

    public string Provider { get; set; } = "OpenRouter";

    public string Model { get; set; } = string.Empty;

    public string PromptVersion { get; set; } = string.Empty;

    public string ExtractionType { get; set; } = "quotation";

    public string? ExtractedJson { get; set; }

    public QuotationExtractionStatus Status { get; set; } = QuotationExtractionStatus.Pending;

    public string? ErrorMessage { get; set; }

    public decimal? ConfidenceSummary { get; set; }

    public int? InputTokens { get; set; }

    public int? OutputTokens { get; set; }

    public int ProcessingDurationMs { get; set; }

    public Guid? CreatedByUserId { get; set; }
}
