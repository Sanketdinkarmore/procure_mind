using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/delegations")]
[Authorize]
public class DelegationsController : ControllerBase
{
    private readonly IApprovalDelegationService _delegations;

    public DelegationsController(IApprovalDelegationService delegations)
    {
        _delegations = delegations;
    }

    [HttpGet("candidates")]
    public async Task<ActionResult<IReadOnlyList<DelegationCandidateDto>>> GetCandidates(
        CancellationToken cancellationToken) =>
        Ok(await _delegations.GetCandidatesAsync(cancellationToken));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApprovalDelegationDto>>> GetMine(
        CancellationToken cancellationToken) =>
        Ok(await _delegations.GetMineAsync(cancellationToken));

    [HttpGet("all")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<IReadOnlyList<ApprovalDelegationDto>>> GetAll(
        CancellationToken cancellationToken) =>
        Ok(await _delegations.GetAllAsync(cancellationToken));

    [HttpPost]
    public async Task<ActionResult<ApprovalDelegationDto>> Create(
        [FromBody] CreateDelegationRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _delegations.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetMine), null, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApprovalDelegationDto>> Update(
        Guid id,
        [FromBody] UpdateDelegationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _delegations.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _delegations.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
