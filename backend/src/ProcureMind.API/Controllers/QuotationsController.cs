using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/quotations")]
[Authorize]
public class QuotationsController : ControllerBase
{
    private const string WriteRoles = $"{RoleNames.Admin},{RoleNames.ProcurementOfficer}";

    private readonly IQuotationService _quotationService;
    private readonly IQuotationDocumentService _quotationDocumentService;

    public QuotationsController(
        IQuotationService quotationService,
        IQuotationDocumentService quotationDocumentService)
    {
        _quotationService = quotationService;
        _quotationDocumentService = quotationDocumentService;
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<QuotationDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _quotationService.GetByIdAsync(id, cancellationToken));
    }

    [HttpGet("{id:guid}/documents")]
    public async Task<ActionResult<IReadOnlyList<QuotationDocumentDto>>> GetDocuments(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _quotationDocumentService.GetDocumentsAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/documents")]
    [Authorize(Roles = WriteRoles)]
    [RequestSizeLimit(QuotationUploadRules.MaxFileSizeBytes)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<QuotationDocumentDto>> UploadDocument(
        Guid id,
        [FromForm] IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return Problem(
                title: "A quotation file is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = file.OpenReadStream();
        var document = await _quotationDocumentService.UploadAsync(
            id,
            stream,
            file.FileName,
            file.ContentType,
            file.Length,
            cancellationToken);

        return CreatedAtAction(nameof(GetDocuments), new { id }, document);
    }

    [HttpGet("{id:guid}/documents/{documentId:guid}/download")]
    public async Task<IActionResult> DownloadDocument(
        Guid id,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var file = await _quotationDocumentService.DownloadAsync(id, documentId, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpPost("{id:guid}/documents/{documentId:guid}/extract")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<QuotationExtractionDto>> ExtractDocument(
        Guid id,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var extraction = await _quotationDocumentService.ExtractAsync(id, documentId, cancellationToken);
        return Accepted(extraction);
    }

    [HttpPost("{id:guid}/documents/{documentId:guid}/apply")]
    [Authorize(Roles = WriteRoles)]
    public async Task<IActionResult> ApplyExtraction(
        Guid id,
        Guid documentId,
        [FromBody] ApplyQuotationExtractionRequest request,
        CancellationToken cancellationToken)
    {
        await _quotationDocumentService.ApplyExtractionAsync(id, documentId, request, cancellationToken);
        return NoContent();
    }
}
