using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Infrastructure.Procurement;

namespace ProcureMind.API.Controllers;

/// <summary>
/// Supporting files for purchase requests and goods receipts. The owner type in the
/// route decides the permission rule inside the service.
/// </summary>
[ApiController]
[Route("api/v1/attachments")]
[Authorize]
public class AttachmentsController : ControllerBase
{
    private readonly IAttachmentService _attachments;

    public AttachmentsController(IAttachmentService attachments)
    {
        _attachments = attachments;
    }

    [HttpGet("{ownerType}/{ownerId:guid}")]
    public async Task<ActionResult<AttachmentListDto>> List(
        string ownerType,
        Guid ownerId,
        CancellationToken cancellationToken) =>
        Ok(await _attachments.ListAsync(ownerType, ownerId, cancellationToken));

    [HttpPost("{ownerType}/{ownerId:guid}")]
    [RequestSizeLimit(AttachmentService.MaxFileSizeBytes)]
    public async Task<ActionResult<AttachmentDto>> Upload(
        string ownerType,
        Guid ownerId,
        [FromForm] string? description,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new AppException("Select a file to upload.", 400);
        }

        await using var stream = file.OpenReadStream();
        var created = await _attachments.UploadAsync(
            ownerType,
            ownerId,
            stream,
            file.FileName,
            file.ContentType,
            file.Length,
            description,
            cancellationToken);

        return CreatedAtAction(nameof(Download), new { id = created.Id }, created);
    }

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var file = await _attachments.DownloadAsync(id, cancellationToken);
        return File(file.Stream, file.ContentType, file.FileName);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _attachments.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
