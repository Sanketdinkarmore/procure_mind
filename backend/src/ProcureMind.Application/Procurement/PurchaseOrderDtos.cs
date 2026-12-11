using ProcureMind.Application.Common;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record PurchaseOrderListQuery(
    string? Search = null,
    string? Status = null,
    Guid? VendorId = null,
    Guid? RfqId = null,
    int Page = 1,
    int PageSize = 20,
    string? SortBy = null,
    bool SortDescending = false);

public record CreatePurchaseOrderRequest(
    Guid RfqId,
    DateOnly? ExpectedDeliveryDate,
    string? PaymentTerms,
    string? TermsAndConditions,
    string? Notes);

public record AmendPurchaseOrderRequest(
    string Reason,
    DateOnly? ExpectedDeliveryDate,
    string? PaymentTerms,
    string? TermsAndConditions,
    string? Notes);

public record CancelPurchaseOrderRequest(string? Reason);

public record ClosePurchaseOrderRequest(string? Note);

public record ApprovePurchaseOrderRequest(string? Note);

public record PurchaseOrderItemDto(
    Guid Id,
    string Description,
    string UnitOfMeasure,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxRate,
    decimal Discount,
    decimal LineTotal,
    decimal ReceivedQuantity,
    decimal RemainingQuantity);

public record PurchaseOrderRevisionDto(
    Guid Id,
    int RevisionNumber,
    string Reason,
    string ChangeSummary,
    string ChangedByName,
    DateTime CreatedAtUtc);

public record PurchaseOrderCommunicationDto(
    Guid Id,
    RfqCommunicationMode Mode,
    RfqCommunicationStatus Status,
    string Recipient,
    string Subject,
    int AttemptCount,
    string? LastError,
    DateTime CreatedAtUtc,
    DateTime? SentAtUtc);

public record PurchaseOrderSummaryDto(
    Guid Id,
    string PoNumber,
    Guid RfqId,
    string RfqNumber,
    Guid VendorId,
    string VendorName,
    string CurrencyCode,
    DateOnly IssueDate,
    DateOnly? ExpectedDeliveryDate,
    PurchaseOrderStatus Status,
    decimal GrandTotal,
    int RevisionNumber,
    DateTime CreatedAtUtc);

public record PurchaseOrderDto(
    Guid Id,
    string PoNumber,
    Guid PurchaseRequestId,
    string RequestNumber,
    string RequestTitle,
    Guid RfqId,
    string RfqNumber,
    Guid VendorId,
    string VendorCode,
    string VendorName,
    string VendorEmail,
    string? VendorAddress,
    Guid VendorSelectionId,
    Guid QuotationId,
    DateOnly IssueDate,
    DateOnly? ExpectedDeliveryDate,
    string CurrencyCode,
    string? PaymentTerms,
    decimal Subtotal,
    decimal TaxTotal,
    decimal DiscountTotal,
    decimal GrandTotal,
    string? TermsAndConditions,
    string? Notes,
    PurchaseOrderStatus Status,
    int RevisionNumber,
    string CreatedByName,
    string? ApprovedByName,
    DateTime? ApprovedAtUtc,
    DateTime? IssuedAtUtc,
    DateTime CreatedAtUtc,
    IReadOnlyList<PurchaseOrderItemDto> Items,
    IReadOnlyList<PurchaseOrderRevisionDto> Revisions,
    IReadOnlyList<PurchaseOrderCommunicationDto> Communications,
    IReadOnlyList<GoodsReceiptDto> Receipts);

public record PurchaseOrderPdfResult(Stream Stream, string ContentType, string FileName);

public record GoodsReceiptLineDto(
    Guid Id,
    Guid PurchaseOrderItemId,
    string Description,
    decimal OrderedQuantity,
    decimal PreviouslyReceivedQuantity,
    decimal ReceivedQuantity,
    decimal DamagedQuantity,
    decimal RejectedQuantity,
    decimal AcceptedQuantity);

public record GoodsReceiptDto(
    Guid Id,
    string ReceiptNumber,
    Guid PurchaseOrderId,
    string PoNumber,
    DateOnly ReceivedDate,
    string ReceivedByName,
    string? DeliveryReference,
    string? Notes,
    DateTime CreatedAtUtc,
    IReadOnlyList<GoodsReceiptLineDto> Lines);

public record CreateGoodsReceiptLineRequest(
    Guid PurchaseOrderItemId,
    decimal ReceivedQuantity,
    decimal DamagedQuantity,
    decimal RejectedQuantity);

public record CreateGoodsReceiptRequest(
    DateOnly? ReceivedDate,
    string? DeliveryReference,
    string? Notes,
    IReadOnlyList<CreateGoodsReceiptLineRequest> Lines);

public record GoodsReceiptListQuery(
    string? Search = null,
    Guid? PurchaseOrderId = null,
    int Page = 1,
    int PageSize = 20);

public interface IPurchaseOrderService
{
    Task<PagedResult<PurchaseOrderSummaryDto>> GetPagedAsync(
        PurchaseOrderListQuery query,
        CancellationToken cancellationToken = default);

    Task<PurchaseOrderDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PurchaseOrderDto> CreateAsync(
        CreatePurchaseOrderRequest request,
        CancellationToken cancellationToken = default);

    Task<PurchaseOrderDto> SubmitAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PurchaseOrderDto> ApproveAsync(
        Guid id,
        ApprovePurchaseOrderRequest request,
        CancellationToken cancellationToken = default);

    Task<PurchaseOrderDto> IssueAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PurchaseOrderDto> AmendAsync(
        Guid id,
        AmendPurchaseOrderRequest request,
        CancellationToken cancellationToken = default);

    Task<PurchaseOrderDto> CancelAsync(
        Guid id,
        CancelPurchaseOrderRequest request,
        CancellationToken cancellationToken = default);

    Task<PurchaseOrderDto> CloseAsync(
        Guid id,
        ClosePurchaseOrderRequest request,
        CancellationToken cancellationToken = default);

    Task<PurchaseOrderDto> SendAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PurchaseOrderDto> RetryCommunicationAsync(
        Guid id,
        Guid communicationId,
        CancellationToken cancellationToken = default);

    Task<PurchaseOrderPdfResult> GetPdfAsync(Guid id, CancellationToken cancellationToken = default);

    Task<GoodsReceiptDto> CreateReceiptAsync(
        Guid purchaseOrderId,
        CreateGoodsReceiptRequest request,
        CancellationToken cancellationToken = default);

    Task<GoodsReceiptDto> GetReceiptAsync(Guid receiptId, CancellationToken cancellationToken = default);

    Task<PagedResult<GoodsReceiptDto>> GetReceiptsPagedAsync(
        GoodsReceiptListQuery query,
        CancellationToken cancellationToken = default);
}
