using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/rfqs")]
[Authorize]
public class RfqsController : ControllerBase
{
    private const string WriteRoles = $"{RoleNames.Admin},{RoleNames.ProcurementOfficer}";

    private readonly IRfqService _rfqService;
    private readonly IQuotationService _quotationService;

    public RfqsController(IRfqService rfqService, IQuotationService quotationService)
    {
        _rfqService = rfqService;
        _quotationService = quotationService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<RfqSummaryDto>>> GetAll(
        [FromQuery] RfqListQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _rfqService.GetPagedAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<RfqDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _rfqService.GetByIdAsync(id, cancellationToken));
    }

    [HttpPost]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<RfqDto>> Create(
        [FromBody] CreateRfqRequest request,
        CancellationToken cancellationToken)
    {
        var rfq = await _rfqService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = rfq.Id }, rfq);
    }

    [HttpPost("{id:guid}/vendors")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<RfqDto>> AddVendor(
        Guid id,
        [FromBody] AddRfqVendorRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _rfqService.AddVendorAsync(id, request, cancellationToken));
    }

    [HttpDelete("{id:guid}/vendors/{vendorId:guid}")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<RfqDto>> RemoveVendor(
        Guid id,
        Guid vendorId,
        CancellationToken cancellationToken)
    {
        return Ok(await _rfqService.RemoveVendorAsync(id, vendorId, cancellationToken));
    }

    [HttpPost("{id:guid}/issue")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<RfqDto>> Issue(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _rfqService.IssueAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<RfqDto>> Close(
        Guid id,
        [FromBody] CloseRfqRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _rfqService.CloseAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<RfqDto>> Cancel(
        Guid id,
        [FromBody] CancelRfqRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _rfqService.CancelAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/send")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<RfqDto>> Send(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _rfqService.SendAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/communications/{communicationId:guid}/retry")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<RfqDto>> RetryCommunication(
        Guid id,
        Guid communicationId,
        CancellationToken cancellationToken)
    {
        return Ok(await _rfqService.RetryCommunicationAsync(id, communicationId, cancellationToken));
    }

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> GetPdf(Guid id, CancellationToken cancellationToken)
    {
        var result = await _rfqService.GetPdfAsync(id, cancellationToken);
        return File(result.Stream, result.ContentType, result.FileName);
    }

    [HttpGet("{id:guid}/quotations")]
    public async Task<ActionResult<PagedResult<QuotationSummaryDto>>> GetQuotations(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _quotationService.GetByRfqAsync(id, page, pageSize, cancellationToken));
    }

    [HttpPost("{id:guid}/quotations")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<QuotationDto>> CreateQuotation(
        Guid id,
        [FromBody] CreateQuotationRequest request,
        CancellationToken cancellationToken)
    {
        var quotation = await _quotationService.CreateAsync(id, request, cancellationToken);
        return CreatedAtAction(
            nameof(QuotationsController.GetById),
            "Quotations",
            new { id = quotation.Id },
            quotation);
    }
}
