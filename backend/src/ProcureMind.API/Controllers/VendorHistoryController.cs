using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/vendors/{vendorId:guid}/history")]
[Authorize]
public class VendorHistoryController : ControllerBase
{
    private readonly IRfqService _rfqService;

    public VendorHistoryController(IRfqService rfqService)
    {
        _rfqService = rfqService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<RfqVendorHistoryItemDto>>> Get(
        Guid vendorId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _rfqService.GetVendorHistoryAsync(vendorId, page, pageSize, cancellationToken));
    }
}
