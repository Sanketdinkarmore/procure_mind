using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/approval-rules")]
[Authorize(Roles = RoleNames.Admin)]
public class ApprovalRulesController : ControllerBase
{
    private readonly IApprovalRuleService _approvalRuleService;

    public ApprovalRulesController(IApprovalRuleService approvalRuleService)
    {
        _approvalRuleService = approvalRuleService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApprovalRuleDto>>> GetAll(
        CancellationToken cancellationToken)
    {
        return Ok(await _approvalRuleService.GetAllAsync(cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<ApprovalRuleDto>> Create(
        [FromBody] CreateApprovalRuleRequest request,
        CancellationToken cancellationToken)
    {
        var rule = await _approvalRuleService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetAll), new { id = rule.Id }, rule);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApprovalRuleDto>> Update(
        Guid id,
        [FromBody] UpdateApprovalRuleRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _approvalRuleService.UpdateAsync(id, request, cancellationToken));
    }
}
