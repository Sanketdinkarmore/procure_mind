using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/audit-logs")]
[Authorize(Roles = RoleNames.Admin)]
public class AuditLogsController : ControllerBase
{
    private readonly IAuditLogService _auditLogService;

    public AuditLogsController(IAuditLogService auditLogService)
    {
        _auditLogService = auditLogService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAll(
        [FromQuery] AuditLogQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _auditLogService.GetPagedAsync(query, cancellationToken));
    }

    [HttpGet("filters")]
    public async Task<ActionResult<IReadOnlyList<AuditLogFilterOptionsDto>>> Filters(
        CancellationToken cancellationToken) =>
        Ok(await _auditLogService.GetFilterOptionsAsync(cancellationToken));

    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] AuditLogQuery query,
        CancellationToken cancellationToken)
    {
        var file = await _auditLogService.ExportCsvAsync(query, cancellationToken);
        return File(file.Content, "text/csv", file.FileName);
    }
}
