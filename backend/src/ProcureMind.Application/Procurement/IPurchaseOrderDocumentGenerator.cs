namespace ProcureMind.Application.Procurement;

public record PurchaseOrderDocumentContext(
    string PoNumber,
    int RevisionNumber,
    string RfqNumber,
    string RequestNumber,
    string RequestTitle,
    string VendorName,
    string VendorCode,
    string VendorEmail,
    string? VendorAddress,
    string CurrencyCode,
    DateOnly IssueDate,
    DateOnly? ExpectedDeliveryDate,
    string? PaymentTerms,
    string? TermsAndConditions,
    string Status,
    string CreatedByName,
    IReadOnlyList<PurchaseOrderItemDto> Items,
    decimal Subtotal,
    decimal TaxTotal,
    decimal DiscountTotal,
    decimal GrandTotal);

public interface IPurchaseOrderDocumentGenerator
{
    Task<byte[]> GenerateAsync(
        PurchaseOrderDocumentContext context,
        CancellationToken cancellationToken = default);
}
