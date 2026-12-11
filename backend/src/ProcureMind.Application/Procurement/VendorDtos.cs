using ProcureMind.Application.Common;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record CreateVendorRequest(
    string? VendorCode,
    string LegalName,
    string ContactPerson,
    string Email,
    string? Phone,
    string? Address,
    string Country,
    string? TaxIdentifier,
    string? PaymentTerms,
    string? Category,
    VendorStatus Status,
    string? Notes);

public record UpdateVendorRequest(
    string? VendorCode,
    string LegalName,
    string ContactPerson,
    string Email,
    string? Phone,
    string? Address,
    string Country,
    string? TaxIdentifier,
    string? PaymentTerms,
    string? Category,
    string? Notes);

public record ChangeVendorStatusRequest(VendorStatus Status, string? Reason);

public record VendorSummaryDto(
    Guid Id,
    string VendorCode,
    string LegalName,
    string ContactPerson,
    string Email,
    string? Category,
    string Country,
    VendorStatus Status,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public record VendorDto(
    Guid Id,
    string VendorCode,
    string LegalName,
    string ContactPerson,
    string Email,
    string? Phone,
    string? Address,
    string Country,
    string? TaxIdentifier,
    string? PaymentTerms,
    string? Category,
    VendorStatus Status,
    string? Notes,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public record VendorListQuery(
    string? Search = null,
    string? Status = null,
    string? Category = null,
    int Page = 1,
    int PageSize = 20,
    string? SortBy = null,
    bool SortDescending = false);

public interface IVendorService
{
    Task<PagedResult<VendorSummaryDto>> GetPagedAsync(
        VendorListQuery query,
        CancellationToken cancellationToken = default);

    Task<VendorDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<VendorDto> CreateAsync(
        CreateVendorRequest request,
        CancellationToken cancellationToken = default);

    Task<VendorDto> UpdateAsync(
        Guid id,
        UpdateVendorRequest request,
        CancellationToken cancellationToken = default);

    Task<VendorDto> ChangeStatusAsync(
        Guid id,
        ChangeVendorStatusRequest request,
        CancellationToken cancellationToken = default);
}
