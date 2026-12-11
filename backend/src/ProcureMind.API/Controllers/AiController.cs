using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/ai")]
[Authorize(Roles = RoleNames.Admin)]
public class AiController : ControllerBase
{
    private readonly IAiUsageService _aiUsageService;

    public AiController(IAiUsageService aiUsageService)
    {
        _aiUsageService = aiUsageService;
    }

    [HttpGet("usage")]
    public async Task<ActionResult<AiUsageSummaryDto>> GetUsage(
        [FromQuery] int recent = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _aiUsageService.GetSummaryAsync(recent, cancellationToken));
    }
}
