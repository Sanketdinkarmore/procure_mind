using ProcureMind.Application.Common;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record InvoiceListQuery(
    string? Search = null,
    string? Status = null,
    Guid? VendorId = null,
    Guid? PurchaseOrderId = null,
    int Page = 1,
    int PageSize = 20);

public record CreateInvoiceRequest(
    Guid VendorId,
    Guid? PurchaseOrderId,
    string? InvoiceNumber,
    DateOnly? InvoiceDate,
    DateOnly? DueDate,
    string? CurrencyCode,
    string? Notes);

public record InvoiceLineInput(
    Guid? PurchaseOrderItemId,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxRate,
    decimal? LineTotal);

public record UpdateInvoiceRequest(
    Guid? PurchaseOrderId,
    string? InvoiceNumber,
    DateOnly? InvoiceDate,
    DateOnly? DueDate,
    string CurrencyCode,
    decimal Subtotal,
    decimal TaxTotal,
    decimal DiscountTotal,
    decimal GrandTotal,
    IReadOnlyList<InvoiceLineInput> Items,
    string? Notes,
    string Reason);

public record ResolveInvoiceDiscrepancyRequest(string Reason);

public record ApproveInvoiceRequest(string? Comments);

public record RejectInvoiceRequest(string Reason);

public record RecordInvoicePaymentRequest(
    string PaymentReference,
    DateOnly? PaymentDate,
    decimal Amount,
    string? PaymentMethod);

public record PaymentListQuery(
    string? Search = null,
    DateOnly? From = null,
    DateOnly? To = null,
    int Page = 1,
    int PageSize = 20);

public record PaymentRowDto(
    Guid Id,
    Guid InvoiceId,
    string? InvoiceNumber,
    Guid VendorId,
    string VendorName,
    Guid? PurchaseOrderId,
    string? PoNumber,
    DateOnly PaymentDate,
    decimal Amount,
    string CurrencyCode,
    string PaymentMethod,
    string PaymentReference,
    string RecordedByName,
    DateTime CreatedAtUtc);

public record InvoiceItemDto(
    Guid Id,
    Guid? PurchaseOrderItemId,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxRate,
    decimal LineTotal);

public record InvoiceDiscrepancyDto(
    Guid Id,
    InvoiceDiscrepancyType Type,
    string ExpectedValue,
    string ActualValue,
    InvoiceDiscrepancySeverity Severity,
    string Explanation,
    bool IsResolved,
    string? ResolutionReason,
    DateTime? ResolvedAtUtc);

public record InvoiceMatchingResultDto(
    Guid Id,
    InvoiceMatchingStatus Status,
    decimal ExpectedSubtotal,
    decimal ExpectedTaxTotal,
    decimal ExpectedGrandTotal,
    DateTime CalculatedAtUtc,
    string CalculatedByName,
    IReadOnlyList<InvoiceDiscrepancyDto> Discrepancies);

public record InvoiceApprovalDto(
    Guid Id,
    InvoiceApprovalDecision Decision,
    string ApproverName,
    string? Comments,
    DateTime DecidedAtUtc);

public record InvoicePaymentDto(
    Guid Id,
    string PaymentReference,
    DateOnly PaymentDate,
    decimal Amount,
    string CurrencyCode,
    string PaymentMethod,
    string Status,
    string RecordedByName,
    DateTime CreatedAtUtc);

public record InvoiceSummaryDto(
    Guid Id,
    string? InvoiceNumber,
    Guid VendorId,
    string VendorName,
    Guid? PurchaseOrderId,
    string? PoNumber,
    DateOnly? InvoiceDate,
    DateOnly? DueDate,
    string CurrencyCode,
    decimal GrandTotal,
    decimal PaidTotal,
    InvoiceStatus Status,
    bool IsDuplicate,
    DateTime CreatedAtUtc);

public record InvoiceDto(
    Guid Id,
    string? InvoiceNumber,
    Guid VendorId,
    string VendorName,
    Guid? PurchaseOrderId,
    string? PoNumber,
    DateOnly? InvoiceDate,
    DateOnly? DueDate,
    string CurrencyCode,
    decimal Subtotal,
    decimal TaxTotal,
    decimal DiscountTotal,
    decimal GrandTotal,
    decimal PaidTotal,
    decimal RemainingAmount,
    InvoiceStatus Status,
    bool IsDuplicate,
    string? Notes,
    string OriginalFileName,
    string ContentType,
    long FileSize,
    string? ExtractedJson,
    string? ExtractionProvider,
    string? ExtractionModel,
    string? ExtractionError,
    int? ExtractionDurationMs,
    string UploadedByName,
    string? ApprovedByName,
    DateTime? ApprovedAtUtc,
    DateTime CreatedAtUtc,
    IReadOnlyList<InvoiceItemDto> Items,
    IReadOnlyList<InvoiceMatchingResultDto> MatchingResults,
    IReadOnlyList<InvoiceApprovalDto> Approvals,
    IReadOnlyList<InvoicePaymentDto> Payments);

public record InvoiceDocumentFile(Stream Stream, string ContentType, string FileName);

public record InvoiceAgingQuery(DateOnly? AsOf = null, Guid? VendorId = null);

public record InvoiceAgingRowDto(
    Guid InvoiceId,
    string? InvoiceNumber,
    string VendorName,
    string? PoNumber,
    DateOnly? DueDate,
    int DaysOverdue,
    string Bucket,
    decimal OutstandingAmount,
    string CurrencyCode,
    InvoiceStatus Status);

/// <summary>
/// Aging totals for one currency. Amounts in different currencies are never added together,
/// so each currency carries its own bucket, outstanding and overdue figures.
/// </summary>
public record InvoiceAgingCurrencySummaryDto(
    string CurrencyCode,
    IReadOnlyDictionary<string, decimal> BucketTotals,
    decimal TotalOutstanding,
    decimal TotalOverdue,
    int OverdueCount);

public record InvoiceAgingSummaryDto(
    DateOnly AsOf,
    IReadOnlyList<InvoiceAgingRowDto> Rows,
    IReadOnlyList<InvoiceAgingCurrencySummaryDto> Currencies);

public record OverdueReminderResultDto(
    int Sent,
    int Skipped,
    int Failed,
    IReadOnlyDictionary<string, decimal> OverdueByCurrency);

public interface IInvoiceService
{
    Task<PagedResult<InvoiceSummaryDto>> GetPagedAsync(
        InvoiceListQuery query,
        CancellationToken cancellationToken = default);

    Task<InvoiceDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<InvoiceDto> CreateAsync(
        CreateInvoiceRequest request,
        Stream content,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default);

    Task<InvoiceDto> ExtractAsync(Guid id, CancellationToken cancellationToken = default);

    Task<InvoiceDto> UpdateAsync(
        Guid id,
        UpdateInvoiceRequest request,
        CancellationToken cancellationToken = default);

    Task<InvoiceDto> MatchAsync(Guid id, CancellationToken cancellationToken = default);

    Task<InvoiceDto> ResolveDiscrepancyAsync(
        Guid id,
        Guid discrepancyId,
        ResolveInvoiceDiscrepancyRequest request,
        CancellationToken cancellationToken = default);

    Task<InvoiceDto> ApproveAsync(
        Guid id,
        ApproveInvoiceRequest request,
        CancellationToken cancellationToken = default);

    Task<InvoiceDto> RejectAsync(
        Guid id,
        RejectInvoiceRequest request,
        CancellationToken cancellationToken = default);

    Task<InvoiceDto> RecordPaymentAsync(
        Guid id,
        RecordInvoicePaymentRequest request,
        CancellationToken cancellationToken = default);

    Task<PagedResult<PaymentRowDto>> GetPaymentsPagedAsync(
        PaymentListQuery query,
        CancellationToken cancellationToken = default);

    Task<InvoiceDocumentFile> GetDocumentAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<InvoiceAgingSummaryDto> GetAgingAsync(
        InvoiceAgingQuery query,
        CancellationToken cancellationToken = default);

    Task<OverdueReminderResultDto> SendOverdueRemindersAsync(
        CancellationToken cancellationToken = default);
}
