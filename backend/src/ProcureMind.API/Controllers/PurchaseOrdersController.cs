using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/purchase-orders")]
[Authorize]
public class PurchaseOrdersController : ControllerBase
{
    private const string WriteRoles = $"{RoleNames.Admin},{RoleNames.ProcurementOfficer}";

    private readonly IPurchaseOrderService _purchaseOrderService;

    public PurchaseOrdersController(IPurchaseOrderService purchaseOrderService)
    {
        _purchaseOrderService = purchaseOrderService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<PurchaseOrderSummaryDto>>> GetAll(
        [FromQuery] PurchaseOrderListQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.GetPagedAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PurchaseOrderDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.GetByIdAsync(id, cancellationToken));
    }

    [HttpPost]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<PurchaseOrderDto>> Create(
        [FromBody] CreatePurchaseOrderRequest request,
        CancellationToken cancellationToken)
    {
        var order = await _purchaseOrderService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    [HttpPost("{id:guid}/submit")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<PurchaseOrderDto>> Submit(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.SubmitAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.FinanceOfficer}")]
    public async Task<ActionResult<PurchaseOrderDto>> Approve(
        Guid id,
        [FromBody] ApprovePurchaseOrderRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.ApproveAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/issue")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<PurchaseOrderDto>> Issue(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.IssueAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/amend")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<PurchaseOrderDto>> Amend(
        Guid id,
        [FromBody] AmendPurchaseOrderRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.AmendAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<PurchaseOrderDto>> Cancel(
        Guid id,
        [FromBody] CancelPurchaseOrderRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.CancelAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<PurchaseOrderDto>> Close(
        Guid id,
        [FromBody] ClosePurchaseOrderRequest? request,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.CloseAsync(
            id,
            request ?? new ClosePurchaseOrderRequest(null),
            cancellationToken));
    }

    [HttpPost("{id:guid}/send")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<PurchaseOrderDto>> Send(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.SendAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/communications/{communicationId:guid}/retry")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<PurchaseOrderDto>> RetryCommunication(
        Guid id,
        Guid communicationId,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.RetryCommunicationAsync(
            id,
            communicationId,
            cancellationToken));
    }

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> GetPdf(Guid id, CancellationToken cancellationToken)
    {
        var result = await _purchaseOrderService.GetPdfAsync(id, cancellationToken);
        return File(result.Stream, result.ContentType, result.FileName);
    }

    [HttpPost("{id:guid}/receipts")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<GoodsReceiptDto>> CreateReceipt(
        Guid id,
        [FromBody] CreateGoodsReceiptRequest request,
        CancellationToken cancellationToken)
    {
        var receipt = await _purchaseOrderService.CreateReceiptAsync(id, request, cancellationToken);
        return CreatedAtAction(
            nameof(GoodsReceiptsController.GetById),
            "GoodsReceipts",
            new { id = receipt.Id },
            receipt);
    }
}
