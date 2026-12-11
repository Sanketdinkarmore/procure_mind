using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/goods-receipts")]
[Authorize]
public class GoodsReceiptsController : ControllerBase
{
    private readonly IPurchaseOrderService _purchaseOrderService;

    public GoodsReceiptsController(IPurchaseOrderService purchaseOrderService)
    {
        _purchaseOrderService = purchaseOrderService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<GoodsReceiptDto>>> GetAll(
        [FromQuery] GoodsReceiptListQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.GetReceiptsPagedAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GoodsReceiptDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _purchaseOrderService.GetReceiptAsync(id, cancellationToken));
    }
}
