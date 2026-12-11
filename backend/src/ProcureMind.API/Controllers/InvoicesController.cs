using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/invoices")]
[Authorize]
public class InvoicesController : ControllerBase
{
    private const string ManageRoles = $"{RoleNames.Admin},{RoleNames.FinanceOfficer}";

    private readonly IInvoiceService _invoiceService;

    public InvoicesController(IInvoiceService invoiceService)
    {
        _invoiceService = invoiceService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<InvoiceSummaryDto>>> GetAll(
        [FromQuery] InvoiceListQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.GetPagedAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<InvoiceDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.GetByIdAsync(id, cancellationToken));
    }

    [HttpPost]
    [Authorize(Roles = ManageRoles)]
    [RequestSizeLimit(InvoiceUploadRules.MaxFileSizeBytes)]
    public async Task<ActionResult<InvoiceDto>> Create(
        [FromForm] Guid vendorId,
        [FromForm] Guid? purchaseOrderId,
        [FromForm] string? invoiceNumber,
        [FromForm] string? invoiceDate,
        [FromForm] string? dueDate,
        [FromForm] string? currencyCode,
        [FromForm] string? notes,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new AppException("Select an invoice file to upload.", 400);
        }

        var request = new CreateInvoiceRequest(
            vendorId,
            purchaseOrderId,
            invoiceNumber,
            ParseDate(invoiceDate, "invoice date"),
            ParseDate(dueDate, "due date"),
            currencyCode,
            notes);

        await using var stream = file.OpenReadStream();
        var invoice = await _invoiceService.CreateAsync(
            request,
            stream,
            file.FileName,
            file.ContentType,
            file.Length,
            cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = invoice.Id }, invoice);
    }

    [HttpPost("{id:guid}/extract")]
    [Authorize(Roles = ManageRoles)]
    public async Task<ActionResult<InvoiceDto>> Extract(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.ExtractAsync(id, cancellationToken));
    }

    [HttpPut("{id:guid}/extracted-data")]
    [Authorize(Roles = ManageRoles)]
    public async Task<ActionResult<InvoiceDto>> UpdateExtractedData(
        Guid id,
        [FromBody] UpdateInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.UpdateAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/match")]
    [Authorize(Roles = ManageRoles)]
    public async Task<ActionResult<InvoiceDto>> Match(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.MatchAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/discrepancies/{discrepancyId:guid}/resolve")]
    [Authorize(Roles = ManageRoles)]
    public async Task<ActionResult<InvoiceDto>> ResolveDiscrepancy(
        Guid id,
        Guid discrepancyId,
        [FromBody] ResolveInvoiceDiscrepancyRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.ResolveDiscrepancyAsync(
            id,
            discrepancyId,
            request,
            cancellationToken));
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = ManageRoles)]
    public async Task<ActionResult<InvoiceDto>> Approve(
        Guid id,
        [FromBody] ApproveInvoiceRequest? request,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.ApproveAsync(
            id,
            request ?? new ApproveInvoiceRequest(null),
            cancellationToken));
    }

    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = ManageRoles)]
    public async Task<ActionResult<InvoiceDto>> Reject(
        Guid id,
        [FromBody] RejectInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.RejectAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/payments")]
    [Authorize(Roles = ManageRoles)]
    public async Task<ActionResult<InvoiceDto>> RecordPayment(
        Guid id,
        [FromBody] RecordInvoicePaymentRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.RecordPaymentAsync(id, request, cancellationToken));
    }

    [HttpGet("aging")]
    [Authorize(Roles = ManageRoles)]
    public async Task<ActionResult<InvoiceAgingSummaryDto>> Aging(
        [FromQuery] DateOnly? asOf,
        [FromQuery] Guid? vendorId,
        CancellationToken cancellationToken) =>
        Ok(await _invoiceService.GetAgingAsync(new InvoiceAgingQuery(asOf, vendorId), cancellationToken));

    [HttpPost("overdue-reminders")]
    [Authorize(Roles = ManageRoles)]
    public async Task<ActionResult<OverdueReminderResultDto>> SendOverdueReminders(
        CancellationToken cancellationToken) =>
        Ok(await _invoiceService.SendOverdueRemindersAsync(cancellationToken));

    [HttpGet("{id:guid}/document")]
    public async Task<IActionResult> GetDocument(Guid id, CancellationToken cancellationToken)
    {
        var file = await _invoiceService.GetDocumentAsync(id, cancellationToken);
        return File(file.Stream, file.ContentType, file.FileName);
    }

    private static DateOnly? ParseDate(string? value, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return DateOnly.TryParse(value, out var date)
            ? date
            : throw new AppException($"The {label} is not a valid date.", 400);
    }
}
