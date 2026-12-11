using ProcureMind.Application.Common;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record QuotationItemRequest(
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxRate = 0m,
    decimal Discount = 0m,
    Guid? MatchedPurchaseRequestItemId = null);

public record CreateQuotationRequest(
    Guid VendorId,
    string? QuotationNumber,
    DateOnly QuotationDate,
    DateOnly? ExpiryDate,
    string? CurrencyCode,
    decimal? Subtotal,
    decimal? TaxTotal,
    decimal? DiscountTotal,
    decimal? GrandTotal,
    int? DeliveryDays,
    int? WarrantyMonths,
    string? PaymentTerms,
    IReadOnlyList<QuotationItemRequest> Items);

public record QuotationItemDto(
    Guid Id,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxRate,
    decimal Discount,
    decimal LineTotal,
    Guid? MatchedPurchaseRequestItemId);

public record QuotationSummaryDto(
    Guid Id,
    Guid RfqId,
    Guid VendorId,
    string VendorCode,
    string LegalName,
    string? QuotationNumber,
    DateOnly QuotationDate,
    DateOnly? ExpiryDate,
    string CurrencyCode,
    decimal Subtotal,
    decimal TaxTotal,
    decimal DiscountTotal,
    decimal GrandTotal,
    int? DeliveryDays,
    int? WarrantyMonths,
    string? PaymentTerms,
    QuotationStatus Status,
    DateTime CreatedAtUtc);

public record QuotationDto(
    Guid Id,
    Guid RfqId,
    Guid VendorId,
    string VendorCode,
    string LegalName,
    string? QuotationNumber,
    DateOnly QuotationDate,
    DateOnly? ExpiryDate,
    string CurrencyCode,
    decimal Subtotal,
    decimal TaxTotal,
    decimal DiscountTotal,
    decimal GrandTotal,
    int? DeliveryDays,
    int? WarrantyMonths,
    string? PaymentTerms,
    QuotationStatus Status,
    DateTime CreatedAtUtc,
    IReadOnlyList<QuotationItemDto> Items);

public interface IQuotationService
{
    Task<QuotationDto> CreateAsync(
        Guid rfqId,
        CreateQuotationRequest request,
        CancellationToken cancellationToken = default);

    Task<PagedResult<QuotationSummaryDto>> GetByRfqAsync(
        Guid rfqId,
        int page = 1,
        int pageSize = 50,
        CancellationToken cancellationToken = default);

    Task<QuotationDto> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}