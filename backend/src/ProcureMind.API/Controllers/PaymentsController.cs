using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/payments")]
[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.FinanceOfficer}")]
public class PaymentsController : ControllerBase
{
    private readonly IInvoiceService _invoiceService;

    public PaymentsController(IInvoiceService invoiceService)
    {
        _invoiceService = invoiceService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<PaymentRowDto>>> GetAll(
        [FromQuery] PaymentListQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.GetPaymentsPagedAsync(query, cancellationToken));
    }
}
