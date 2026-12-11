using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record PurchaseRequestItemInput(
    string ItemName,
    string? Description,
    decimal Quantity,
    string UnitOfMeasure,
    decimal EstimatedUnitPrice,
    string? SpecificationsJson);

public record CreatePurchaseRequestRequest(
    string Title,
    string? Description,
    string BusinessJustification,
    Guid? DepartmentId,
    PurchaseRequestPriority Priority,
    string CurrencyCode,
    DateOnly RequestedDeliveryDate,
    IReadOnlyList<PurchaseRequestItemInput> Items);

public record UpdatePurchaseRequestRequest(
    string Title,
    string? Description,
    string BusinessJustification,
    Guid? DepartmentId,
    PurchaseRequestPriority Priority,
    string CurrencyCode,
    DateOnly RequestedDeliveryDate,
    IReadOnlyList<PurchaseRequestItemInput> Items);

public record CancelPurchaseRequestRequest(string? Reason);

public record ApprovalDecisionRequest(ApprovalDecisionType Decision, string? Comments);

public record RequestChangesRequest(string Reason);

public record PurchaseRequestItemDto(
    Guid Id,
    string ItemName,
    string? Description,
    decimal Quantity,
    string UnitOfMeasure,
    decimal EstimatedUnitPrice,
    decimal EstimatedLineTotal,
    string? SpecificationsJson);

public record PurchaseRequestSummaryDto(
    Guid Id,
    string RequestNumber,
    string Title,
    Guid RequesterId,
    string RequesterName,
    Guid DepartmentId,
    string DepartmentName,
    string CurrencyCode,
    decimal EstimatedTotal,
    PurchaseRequestPriority Priority,
    PurchaseRequestStatus Status,
    DateOnly RequestedDeliveryDate,
    DateTime CreatedAtUtc,
    DateTime? SubmittedAtUtc);

public record PurchaseRequestDto(
    Guid Id,
    string RequestNumber,
    string Title,
    string? Description,
    string BusinessJustification,
    Guid RequesterId,
    string RequesterName,
    Guid DepartmentId,
    string DepartmentName,
    string CurrencyCode,
    decimal EstimatedTotal,
    PurchaseRequestPriority Priority,
    PurchaseRequestStatus Status,
    DateOnly RequestedDeliveryDate,
    DateTime CreatedAtUtc,
    DateTime? SubmittedAtUtc,
    IReadOnlyList<PurchaseRequestItemDto> Items,
    IReadOnlyList<StatusHistoryDto> StatusHistory);

public record StatusHistoryDto(
    PurchaseRequestStatus? FromStatus,
    PurchaseRequestStatus ToStatus,
    string ChangedByName,
    string? Comment,
    DateTime ChangedAtUtc);

public record ApprovalStepDto(
    int StepNumber,
    string RequiredRole,
    decimal? MaximumApproverAmount,
    string Status,
    string? DecidedByName,
    string? Comments,
    DateTime? DecidedAtUtc);

public record ApprovalTimelineDto(
    Guid InstanceId,
    ApprovalInstanceStatus Status,
    int CurrentStep,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc,
    IReadOnlyList<ApprovalStepDto> Steps);

public record PurchaseRequestListQuery(
    string? Search = null,
    string? Status = null,
    Guid? DepartmentId = null,
    Guid? RequesterId = null,
    bool AwaitingMyAction = false,
    int Page = 1,
    int PageSize = 20,
    string? SortBy = null,
    bool SortDescending = false);
