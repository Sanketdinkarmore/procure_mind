using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record ComparisonItemCellDto(
    Guid QuotationId,
    decimal? Quantity,
    decimal? UnitPrice,
    decimal? LineTotal,
    bool IsMissing,
    bool QuantityMismatch);

public record ComparisonItemRowDto(
    Guid RfqItemId,
    string Description,
    decimal Quantity,
    string UnitOfMeasure,
    decimal TargetUnitPrice,
    IReadOnlyList<ComparisonItemCellDto> Cells);

public record ComparisonQuotationColumnDto(
    Guid QuotationId,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    string CurrencyCode,
    decimal Subtotal,
    decimal TaxTotal,
    decimal DiscountTotal,
    decimal GrandTotal,
    decimal CalculatedItemTotal,
    int? DeliveryDays,
    int? WarrantyMonths,
    string? PaymentTerms,
    DateOnly? ExpiryDate,
    bool IsExpired,
    bool IsComplete,
    bool IsComparable,
    int Rank,
    bool IsCheapest,
    IReadOnlyList<string> MissingInformation,
    IReadOnlyList<string> Warnings);

public record VendorSelectionDto(
    Guid Id,
    Guid RfqId,
    Guid SelectedQuotationId,
    Guid SelectedVendorId,
    string VendorName,
    string SelectedByName,
    string DecisionReason,
    Guid? AiRecommendationId,
    DateTime SelectedAtUtc,
    DateTime? SupersededAtUtc);

public record AiRecommendationNoteDto(
    Guid QuotationId,
    IReadOnlyList<string> Advantages,
    IReadOnlyList<string> Disadvantages,
    IReadOnlyList<string> Risks);

public record AiRecommendationContentDto(
    Guid QuotationId,
    Guid VendorId,
    string Reason,
    IReadOnlyList<AiRecommendationNoteDto> Comparisons,
    IReadOnlyList<string> Tradeoffs,
    bool RequiresHumanReview);

public record AiRecommendationDto(
    Guid Id,
    Guid RfqId,
    AiRecommendationStatus Status,
    string? Provider,
    string? Model,
    string PromptVersion,
    string? ErrorMessage,
    int? InputTokens,
    int? OutputTokens,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc,
    AiRecommendationContentDto? Recommendation);

public record RfqComparisonDto(
    Guid RfqId,
    string RfqNumber,
    RfqStatus Status,
    string CurrencyCode,
    DateOnly ClosingDate,
    IReadOnlyList<ComparisonQuotationColumnDto> Quotations,
    IReadOnlyList<ComparisonItemRowDto> Items,
    IReadOnlyList<string> MissingInformation,
    Guid? DeterministicRecommendationQuotationId,
    string? DeterministicRecommendationBasis,
    VendorSelectionDto? Selection,
    AiRecommendationDto? LatestRecommendation);

public record SelectVendorRequest(Guid QuotationId, string DecisionReason, Guid? AiRecommendationId);

/// <summary>Per-quotation evaluation produced by the deterministic engine.</summary>
public record ComparisonQuotationEvaluation(
    Guid QuotationId,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    string CurrencyCode,
    decimal Subtotal,
    decimal TaxTotal,
    decimal DiscountTotal,
    decimal GrandTotal,
    decimal CalculatedItemTotal,
    int? DeliveryDays,
    int? WarrantyMonths,
    string? PaymentTerms,
    DateOnly? ExpiryDate,
    bool IsExpired,
    bool IsComplete,
    bool IsComparable,
    int Rank,
    bool IsCheapest,
    IReadOnlyDictionary<Guid, QuotationItem> MatchedItems,
    IReadOnlyList<string> MissingInformation,
    IReadOnlyList<string> Warnings);

public record QuotationComparisonEvaluation(
    IReadOnlyList<ComparisonQuotationEvaluation> Quotations,
    IReadOnlyList<ComparisonItemRowDto> Items,
    IReadOnlyList<string> MissingInformation,
    Guid? DeterministicRecommendationQuotationId,
    string? DeterministicRecommendationBasis);

public record QuotationComparisonProviderResult(
    string RawJson,
    string Provider,
    string Model,
    int? InputTokens,
    int? OutputTokens,
    int ProcessingDurationMs);

/// <summary>
/// Sends the deterministic fact sheet to an LLM and returns its raw JSON answer.
/// The answer is only ever used for explanation, never as a source of values.
/// </summary>
public interface IQuotationComparisonAdvisor
{
    Task<QuotationComparisonProviderResult> RecommendAsync(
        string factSheetJson,
        CancellationToken cancellationToken = default);
}

public interface IQuotationComparisonQueue
{
    ValueTask EnqueueAsync(Guid recommendationId, CancellationToken cancellationToken = default);
}

public interface IQuotationComparisonService
{
    Task<RfqComparisonDto> GetComparisonAsync(Guid rfqId, CancellationToken cancellationToken = default);

    Task<AiRecommendationDto> RequestRecommendationAsync(
        Guid rfqId,
        CancellationToken cancellationToken = default);

    Task<VendorSelectionDto> SelectVendorAsync(
        Guid rfqId,
        SelectVendorRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VendorSelectionDto>> GetSelectionsAsync(
        Guid rfqId,
        CancellationToken cancellationToken = default);
}
