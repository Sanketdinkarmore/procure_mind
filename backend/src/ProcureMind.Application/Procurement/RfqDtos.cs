using ProcureMind.Application.Common;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record RfqListQuery(
    string? Search = null,
    string? Status = null,
    Guid? PurchaseRequestId = null,
    int Page = 1,
    int PageSize = 20,
    string? SortBy = null,
    bool SortDescending = false);

public record CreateRfqRequest(
    Guid PurchaseRequestId,
    DateOnly? ClosingDate,
    string? Description,
    IReadOnlyList<Guid>? VendorIds);

public record AddRfqVendorRequest(Guid VendorId, bool AllowInactive = false, string? Reason = null);

public record CloseRfqRequest(string? Reason);

public record CancelRfqRequest(string? Reason);

public record RfqItemDto(
    Guid Id,
    Guid? SourcePurchaseRequestItemId,
    string Description,
    decimal Quantity,
    string UnitOfMeasure,
    decimal TargetUnitPrice,
    decimal EstimatedLineTotal);

public record RfqVendorDto(
    Guid Id,
    Guid VendorId,
    string VendorCode,
    string LegalName,
    string Email,
    VendorStatus VendorStatus,
    RfqCommunicationStatus? CommunicationStatus,
    DateTime? SentAtUtc,
    DateTime? ResponseReceivedAtUtc);

public record RfqCommunicationDto(
    Guid Id,
    Guid? RfqVendorId,
    string? VendorName,
    RfqCommunicationMode Mode,
    RfqCommunicationStatus Status,
    string Recipient,
    string Subject,
    int AttemptCount,
    string? LastError,
    DateTime CreatedAtUtc,
    DateTime? SentAtUtc);

public record RfqDocumentDto(
    Guid Id,
    string ContentType,
    long FileSize,
    DateTime CreatedAtUtc);

public record RfqPdfResult(Stream Stream, string ContentType, string FileName);

public record RfqSummaryDto(
    Guid Id,
    string RfqNumber,
    Guid PurchaseRequestId,
    string RequestNumber,
    string RequestTitle,
    string CurrencyCode,
    DateOnly IssueDate,
    DateOnly ClosingDate,
    RfqStatus Status,
    int VendorCount,
    decimal EstimatedValue,
    DateTime CreatedAtUtc,
    DateTime? IssuedAtUtc);

public record RfqDto(
    Guid Id,
    string RfqNumber,
    Guid PurchaseRequestId,
    string RequestNumber,
    string RequestTitle,
    string CurrencyCode,
    string? Description,
    DateOnly IssueDate,
    DateOnly ClosingDate,
    RfqStatus Status,
    Guid CreatedByUserId,
    string CreatedByName,
    DateTime CreatedAtUtc,
    DateTime? IssuedAtUtc,
    IReadOnlyList<RfqItemDto> Items,
    IReadOnlyList<RfqVendorDto> Vendors,
    IReadOnlyList<RfqCommunicationDto> Communications,
    IReadOnlyList<RfqDocumentDto> Documents);

public record RfqVendorHistoryItemDto(
    Guid RfqId,
    string RfqNumber,
    RfqStatus Status,
    string CurrencyCode,
    DateOnly ClosingDate,
    DateTime InvitedAtUtc,
    RfqCommunicationStatus? CommunicationStatus);

public interface IRfqService
{
    Task<PagedResult<RfqSummaryDto>> GetPagedAsync(
        RfqListQuery query,
        CancellationToken cancellationToken = default);

    Task<RfqDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<RfqDto> CreateAsync(
        CreateRfqRequest request,
        CancellationToken cancellationToken = default);

    Task<RfqDto> AddVendorAsync(
        Guid id,
        AddRfqVendorRequest request,
        CancellationToken cancellationToken = default);

    Task<RfqDto> RemoveVendorAsync(
        Guid id,
        Guid vendorId,
        CancellationToken cancellationToken = default);

    Task<RfqDto> IssueAsync(Guid id, CancellationToken cancellationToken = default);

    Task<RfqDto> CloseAsync(
        Guid id,
        CloseRfqRequest request,
        CancellationToken cancellationToken = default);

    Task<RfqDto> CancelAsync(
        Guid id,
        CancelRfqRequest request,
        CancellationToken cancellationToken = default);

    Task<RfqDto> SendAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<RfqDto> RetryCommunicationAsync(
        Guid rfqId,
        Guid communicationId,
        CancellationToken cancellationToken = default);

    Task<RfqPdfResult> GetPdfAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<RfqVendorHistoryItemDto>> GetVendorHistoryAsync(
        Guid vendorId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
