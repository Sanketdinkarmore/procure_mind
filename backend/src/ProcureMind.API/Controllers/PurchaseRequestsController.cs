using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/purchase-requests")]
[Authorize]
public class PurchaseRequestsController : ControllerBase
{
    private readonly IPurchaseRequestService _purchaseRequestService;

    public PurchaseRequestsController(IPurchaseRequestService purchaseRequestService)
    {
        _purchaseRequestService = purchaseRequestService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<PurchaseRequestSummaryDto>>> GetAll(
        [FromQuery] PurchaseRequestListQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseRequestService.GetPagedAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PurchaseRequestDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseRequestService.GetByIdAsync(id, cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<PurchaseRequestDto>> Create(
        [FromBody] CreatePurchaseRequestRequest request,
        CancellationToken cancellationToken)
    {
        var purchaseRequest = await _purchaseRequestService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = purchaseRequest.Id }, purchaseRequest);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PurchaseRequestDto>> Update(
        Guid id,
        [FromBody] UpdatePurchaseRequestRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseRequestService.UpdateAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/submit")]
    public async Task<ActionResult<PurchaseRequestDto>> Submit(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseRequestService.SubmitAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<PurchaseRequestDto>> Cancel(
        Guid id,
        [FromBody] CancelPurchaseRequestRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseRequestService.CancelAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/request-changes")]
    public async Task<ActionResult<PurchaseRequestDto>> RequestChanges(
        Guid id,
        [FromBody] RequestChangesRequest request,
        CancellationToken cancellationToken)
    {
        var decision = new ApprovalDecisionRequest(ApprovalDecisionType.ChangesRequested, request.Reason);
        return Ok(await _purchaseRequestService.DecideAsync(id, decision, cancellationToken));
    }

    [HttpGet("{id:guid}/approvals")]
    public async Task<ActionResult<ApprovalTimelineDto>> GetApprovals(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseRequestService.GetApprovalsAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/approvals/decision")]
    public async Task<ActionResult<PurchaseRequestDto>> Decide(
        Guid id,
        [FromBody] ApprovalDecisionRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseRequestService.DecideAsync(id, request, cancellationToken));
    }
}
