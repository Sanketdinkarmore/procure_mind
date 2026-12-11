using ProcureMind.Application.Common;

namespace ProcureMind.Application.Procurement;

public interface IPurchaseRequestService
{
    Task<PagedResult<PurchaseRequestSummaryDto>> GetPagedAsync(
        PurchaseRequestListQuery query,
        CancellationToken cancellationToken = default);

    Task<PurchaseRequestDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PurchaseRequestDto> CreateAsync(
        CreatePurchaseRequestRequest request,
        CancellationToken cancellationToken = default);

    Task<PurchaseRequestDto> UpdateAsync(
        Guid id,
        UpdatePurchaseRequestRequest request,
        CancellationToken cancellationToken = default);

    Task<PurchaseRequestDto> SubmitAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PurchaseRequestDto> CancelAsync(
        Guid id,
        CancelPurchaseRequestRequest request,
        CancellationToken cancellationToken = default);

    Task<ApprovalTimelineDto> GetApprovalsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PurchaseRequestDto> DecideAsync(
        Guid id,
        ApprovalDecisionRequest request,
        CancellationToken cancellationToken = default);
}
